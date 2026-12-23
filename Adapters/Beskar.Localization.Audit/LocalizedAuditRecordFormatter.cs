using System.Text.Json;
using Beskar.Audit.Contracts.Delegates;
using Beskar.Audit.Contracts.Interfaces;
using Beskar.Audit.Contracts.Models;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Formatting;
using Beskar.Memory.Owners;

namespace Beskar.Localization.Audit;

/// <summary>
/// Zero-reflection formatter turning persisted <see cref="AuditRecord"/> payloads into localized messages
/// via <see cref="ILocalizationFormatter"/> and exposing a standard <see cref="AuditRecordLocalizedFormatter"/> delegate.
/// </summary>
public sealed class LocalizedAuditRecordFormatter
{
   private const int StackKeyLimit = 128;

   private readonly ILocalizationFormatter _formatter;
   private readonly ILocalizationCatalogRegistry _registry;
   private readonly IAuditEventCatalog? _auditCatalog;
   private readonly string _keyPrefix;

   /// <summary>Initializes a new <see cref="LocalizedAuditRecordFormatter"/>.</summary>
   public LocalizedAuditRecordFormatter(
      ILocalizationFormatter formatter,
      ILocalizationCatalogRegistry registry,
      string keyPrefix = "audit.",
      IAuditEventCatalog? auditCatalog = null)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      ArgumentNullException.ThrowIfNull(registry);

      _formatter = formatter;
      _registry = registry;
      _keyPrefix = keyPrefix ?? string.Empty;
      _auditCatalog = auditCatalog;
   }

   /// <summary>Returns an <see cref="AuditRecordLocalizedFormatter"/> delegate suitable for Beskar.Audit hydration and export pipelines.</summary>
   public AuditRecordLocalizedFormatter AsDelegate()
      => FormatRecord;

   /// <summary>Formats a persisted <see cref="AuditRecord"/> in <paramref name="language"/> without reflection.</summary>
   public string? FormatRecord(
      AuditRecord record,
      string? language,
      IAuditRedactor? redactor = null,
      IAuditPersonalDataProtector? protector = null,
      IAuditUpcasterPipeline? upcasters = null)
   {
      ArgumentNullException.ThrowIfNull(record);
      _ = redactor;
      _ = protector;

      if (string.IsNullOrWhiteSpace(record.EventCode))
      {
         return record.Message;
      }

      var effectiveLocale = string.IsNullOrWhiteSpace(language)
         ? _registry.DefaultLocale.Canonical.AsSpan()
         : language.AsSpan();

      var scopeSpan = record.ScopeId is null ? [] : record.ScopeId.AsSpan();
      var payloadUtf8 = ResolvePayloadBytes(record, upcasters);
      var args = ExtractArguments(record, payloadUtf8.Span);
      var temp = CharBufferWriterPool.Rent();

      try
      {
         if (!string.IsNullOrEmpty(_keyPrefix))
         {
            var prefix = _keyPrefix.AsSpan();
            var eventSpan = record.EventCode.AsSpan();
            var totalLen = prefix.Length + eventSpan.Length;
            Span<char> stackBuf = stackalloc char[StackKeyLimit];
            using var owner = totalLen <= stackBuf.Length
               ? new SpanOwner<char>(stackBuf[..totalLen])
               : new SpanOwner<char>(totalLen, clearArray: false);

            prefix.CopyTo(owner.Span);
            eventSpan.CopyTo(owner.Span[prefix.Length..]);

            if (_formatter.TryWrite(effectiveLocale, owner.Span, args, temp, scopeId: scopeSpan))
            {
               return new string(temp.WrittenSpan);
            }
         }

         if (_formatter.TryWrite(effectiveLocale, record.EventCode.AsSpan(), args, temp, scopeId: scopeSpan))
         {
            return new string(temp.WrittenSpan);
         }

         return record.Message;
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   private ReadOnlyMemory<byte> ResolvePayloadBytes(AuditRecord record, IAuditUpcasterPipeline? upcasters)
   {
      var payload = record.PayloadUtf8;

      if (upcasters is not null
         && _auditCatalog is not null
         && _auditCatalog.TryGetDescriptor(record.EventCode, out var descriptor)
         && descriptor is not null
         && record.EventVersion < descriptor.Version)
      {
         payload = upcasters.Upcast(record.EventCode, record.EventVersion, descriptor.Version, payload);
      }

      return payload;
   }

   private static LocalizationArgument[] ExtractArguments(AuditRecord record, ReadOnlySpan<byte> payloadUtf8)
   {
      var list = new List<LocalizationArgument>(12)
      {
         LocalizationArgument.String("eventCode", record.EventCode),
         LocalizationArgument.String("category", record.Category),
         LocalizationArgument.String("severity", record.Severity.ToString()),
         LocalizationArgument.DateTimeOffset("occurredAt", record.OccurredAtUtc)
      };

      if (!string.IsNullOrEmpty(record.ActorId))
      {
         list.Add(LocalizationArgument.String("actor", record.ActorId));
      }

      if (!string.IsNullOrEmpty(record.TargetId))
      {
         list.Add(LocalizationArgument.String("target", record.TargetId));
      }

      if (!string.IsNullOrEmpty(record.ScopeId))
      {
         list.Add(LocalizationArgument.String("scope", record.ScopeId));
      }

      if (!string.IsNullOrEmpty(record.ScopeType))
      {
         list.Add(LocalizationArgument.String("scopeType", record.ScopeType));
      }

      ExtractJsonPayloadFields(payloadUtf8, list);
      ExtractJsonPayloadFields(record.ExtraUtf8.Span, list);

      return [.. list];
   }

   private static void ExtractJsonPayloadFields(ReadOnlySpan<byte> utf8Json, List<LocalizationArgument> list)
   {
      if (utf8Json.IsEmpty)
      {
         return;
      }

      try
      {
         var reader = new Utf8JsonReader(utf8Json);

         if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
         {
            return;
         }

         while (reader.Read())
         {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
               break;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
               continue;
            }

            var propName = reader.GetString();

            if (string.IsNullOrEmpty(propName) || !reader.Read())
            {
               break;
            }

            switch (reader.TokenType)
            {
               case JsonTokenType.String:
                  list.Add(LocalizationArgument.String(propName, reader.GetString()));
                  break;

               case JsonTokenType.Number:
                  if (reader.TryGetInt64(out var i64))
                  {
                     list.Add(LocalizationArgument.Int64(propName, i64));
                  }
                  else if (reader.TryGetDecimal(out var dec))
                  {
                     list.Add(LocalizationArgument.Decimal(propName, dec));
                  }
                  else if (reader.TryGetDouble(out var dbl))
                  {
                     list.Add(LocalizationArgument.Double(propName, dbl));
                  }

                  break;

               case JsonTokenType.True:
                  list.Add(LocalizationArgument.Boolean(propName, true));
                  break;

               case JsonTokenType.False:
                  list.Add(LocalizationArgument.Boolean(propName, false));
                  break;

               case JsonTokenType.StartObject:
               case JsonTokenType.StartArray:
                  reader.Skip();
                  break;
            }
         }
      }
      catch (JsonException)
      {
         // ignored
      }
   }
}
