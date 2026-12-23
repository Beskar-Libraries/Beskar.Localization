using System.Buffers;
using System.Text.Json;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Memory.Pools;
using Microsoft.AspNetCore.Http;

namespace Beskar.Localization.AspNetCore;

/// <summary>
/// Writes buffered RFC 9457 localized <c>application/problem+json</c> payloads cleanly to <see cref="HttpResponse"/>
/// without reflection and without disposing a JSON writer directly over an aborted pipe.
/// </summary>
public static class LocalizedProblemDetailsWriter
{
   private const string DefaultProblemType = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
   private const int DefaultBufferCapacity = 512;
   private const int MaxRetainedBufferCapacity = 8192;

   private static readonly ObjectPool<ArrayBufferWriter<byte>> BufferPool = new(new ObjectPoolOptions<ArrayBufferWriter<byte>>
   {
      FactoryFunc = static () => new ArrayBufferWriter<byte>(DefaultBufferCapacity),
      ReturnFunc = static writer =>
      {
         writer.ResetWrittenCount();
         return writer.Capacity <= MaxRetainedBufferCapacity;
      },
      MaxSize = 64,
      InitialSize = 4
   });

   /// <summary>Formats <paramref name="titleKey"/> (and optional <paramref name="detailKey"/>) for the active request locale and writes an RFC 9457 response.</summary>
   public static ValueTask WriteLocalizedProblemAsync(
      HttpContext httpContext,
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> titleKey,
      ReadOnlySpan<char> detailKey = default,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      int statusCode = StatusCodes.Status400BadRequest,
      string type = DefaultProblemType,
      IReadOnlyDictionary<string, string[]>? errors = null,
      CancellationToken cancellationToken = default)
   {
      ArgumentNullException.ThrowIfNull(httpContext);
      ArgumentNullException.ThrowIfNull(formatter);

      var context = httpContext.GetLocalizationContext();
      var locale = context?.Locale ?? LocaleTag.English;
      var scopeSpan = context?.ScopeId is null ? [] : context.ScopeId.AsSpan();
      var localeSpan = locale.Canonical.AsSpan();

      var title = formatter.Format(localeSpan, titleKey, arguments, scopeId: scopeSpan);
      var detail = detailKey.IsEmpty
         ? null
         : formatter.Format(localeSpan, detailKey, arguments, scopeId: scopeSpan);

      return WriteProblemAsync(httpContext, locale, title, detail, statusCode, type, errors, cancellationToken);
   }

   /// <summary>Writes a localized RFC 9457 <c>application/problem+json</c> HTTP response buffered before touching the response pipe.</summary>
   public static async ValueTask WriteProblemAsync(
      HttpContext httpContext,
      LocaleTag locale,
      string title,
      string? detail = null,
      int statusCode = StatusCodes.Status400BadRequest,
      string type = DefaultProblemType,
      IReadOnlyDictionary<string, string[]>? errors = null,
      CancellationToken cancellationToken = default)
   {
      ArgumentNullException.ThrowIfNull(httpContext);
      ArgumentNullException.ThrowIfNull(title);
      ArgumentNullException.ThrowIfNull(type);

      var effectiveLocale = locale.IsEmpty ? LocaleTag.English : locale;
      var buffer = BufferPool.Get(null);

      try
      {
         await using (var json = new Utf8JsonWriter(buffer))
         {
            json.WriteStartObject();
            json.WriteString("type", type);
            json.WriteString("title", title);
            json.WriteNumber("status", statusCode);

            if (!string.IsNullOrEmpty(detail))
            {
               json.WriteString("detail", detail);
            }

            if (!string.IsNullOrEmpty(httpContext.Request.Path.Value))
            {
               json.WriteString("instance", httpContext.Request.Path.Value);
            }

            json.WriteString("language", effectiveLocale.Canonical);

            if (errors is { Count: > 0 })
            {
               json.WritePropertyName("errors");
               json.WriteStartObject();

               foreach (var pair in errors)
               {
                  json.WritePropertyName(string.IsNullOrEmpty(pair.Key) ? "_" : pair.Key);
                  json.WriteStartArray();

                  if (pair.Value is not null)
                  {
                     for (var i = 0; i < pair.Value.Length; i++)
                     {
                        json.WriteStringValue(pair.Value[i]);
                     }
                  }

                  json.WriteEndArray();
               }

               json.WriteEndObject();
            }

            json.WriteEndObject();
            json.Flush();
         }

         if (httpContext.Response.HasStarted)
         {
            return;
         }

         httpContext.Response.StatusCode = statusCode;
         httpContext.Response.ContentType = "application/problem+json; charset=utf-8";
         httpContext.Response.Headers.ContentLanguage = effectiveLocale.Canonical;
         httpContext.Response.ContentLength = buffer.WrittenCount;

         await httpContext.Response.BodyWriter.WriteAsync(buffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
      }
      finally
      {
         BufferPool.Return(buffer);
      }
   }
}
