using System.Buffers;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Formatting;

namespace Beskar.Localization.Pages;

/// <summary>
/// Zero-allocation HTML writer helpers for Beskar.Pages rendering XSS-safe localized content,
/// <c>&lt;html lang dir&gt;</c> tags, canonical links, and SEO <c>hreflang</c> alternate links directly to <see cref="IBufferWriter{T}"/>.
/// </summary>
public static class HtmlEscapedLocalizationWriter
{
   /// <summary>Writes <c>&lt;html lang="..." dir="..."&gt;</c> directly as UTF-8 bytes into <paramref name="writer"/>.</summary>
   public static void WriteHtmlOpenTagUtf8(IBufferWriter<byte> writer, LocaleTag locale)
   {
      ArgumentNullException.ThrowIfNull(writer);

      var effective = locale.IsEmpty ? LocaleTag.English : locale;

      LocalizationBufferWriter.WriteLiteralUtf8(writer, "<html lang=\""u8);
      LocalizationBufferWriter.WriteTextUtf8(writer, effective.Canonical.AsSpan(), TextEscapeMode.HtmlAttribute);
      LocalizationBufferWriter.WriteLiteralUtf8(writer, "\" dir=\""u8);
      LocalizationBufferWriter.WriteLiteralUtf8(writer, effective.IsRightToLeft ? "rtl"u8 : "ltr"u8);
      LocalizationBufferWriter.WriteLiteralUtf8(writer, "\">"u8);
   }

   /// <summary>Writes an SEO <c>&lt;link rel="canonical" href="..." /&gt;</c> element directly as UTF-8 bytes.</summary>
   public static void WriteCanonicalLinkUtf8(IBufferWriter<byte> writer, ReadOnlySpan<char> canonicalUrl)
   {
      ArgumentNullException.ThrowIfNull(writer);

      LocalizationBufferWriter.WriteLiteralUtf8(writer, "<link rel=\"canonical\" href=\""u8);
      LocalizationBufferWriter.WriteTextUtf8(writer, canonicalUrl, TextEscapeMode.HtmlAttribute);
      LocalizationBufferWriter.WriteLiteralUtf8(writer, "\" />\n"u8);
   }

   /// <summary>Writes all SEO <c>&lt;link rel="alternate" hreflang="..." href="..." /&gt;</c> elements directly as UTF-8 bytes.</summary>
   public static void WriteAlternateLinksUtf8(IBufferWriter<byte> writer, IReadOnlyList<AlternateLocaleLink> links)
   {
      ArgumentNullException.ThrowIfNull(writer);
      ArgumentNullException.ThrowIfNull(links);

      for (var i = 0; i < links.Count; i++)
      {
         var link = links[i];

         LocalizationBufferWriter.WriteLiteralUtf8(writer, "<link rel=\"alternate\" hreflang=\""u8);
         LocalizationBufferWriter.WriteTextUtf8(writer, link.HrefLang.AsSpan(), TextEscapeMode.HtmlAttribute);
         LocalizationBufferWriter.WriteLiteralUtf8(writer, "\" href=\""u8);
         LocalizationBufferWriter.WriteTextUtf8(writer, link.Href.AsSpan(), TextEscapeMode.HtmlAttribute);
         LocalizationBufferWriter.WriteLiteralUtf8(writer, "\" />\n"u8);
      }
   }

   /// <summary>Writes a localized message directly as HTML-escaped UTF-16 characters into <paramref name="writer"/> preventing XSS from untrusted placeholder values.</summary>
   public static bool WriteHtmlSafe(
      IBufferWriter<char> writer,
      ILocalizationFormatter formatter,
      LocaleTag locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      bool isAttribute = false,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(writer);
      ArgumentNullException.ThrowIfNull(formatter);

      var effective = locale.IsEmpty ? LocaleTag.English : locale;
      var mode = isAttribute ? TextEscapeMode.HtmlAttribute : TextEscapeMode.Html;
      return formatter.TryWrite(effective.Canonical.AsSpan(), key, arguments, writer, mode, scopeId);
   }

   /// <summary>Writes a localized message directly as HTML-escaped UTF-8 bytes into <paramref name="writer"/> preventing XSS from untrusted placeholder values.</summary>
   public static bool WriteHtmlSafeUtf8(
      IBufferWriter<byte> writer,
      ILocalizationFormatter formatter,
      LocaleTag locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      bool isAttribute = false,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(writer);
      ArgumentNullException.ThrowIfNull(formatter);

      var effective = locale.IsEmpty ? LocaleTag.English : locale;
      var mode = isAttribute ? TextEscapeMode.HtmlAttribute : TextEscapeMode.Html;
      return formatter.TryWriteUtf8(effective.Canonical.AsSpan(), key, arguments, writer, mode, scopeId);
   }
}
