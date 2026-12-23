using System.Buffers;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Pages;

/// <summary>
/// Immutable per-page rendering context supplying HTML language/direction attributes, SEO alternate links, and catalog access for Beskar.Pages.
/// </summary>
public sealed class LocalizedPageContext
{
   /// <summary>Gets the active canonical BCP-47 locale.</summary>
   public LocaleTag Locale { get; }

   /// <summary>Gets the script writing direction (<see cref="TextDirection.LeftToRight"/> or <see cref="TextDirection.RightToLeft"/>).</summary>
   public TextDirection Direction => Locale.Direction;

   /// <summary>Gets the HTML <c>lang</c> attribute value (for example, <c>"de-AT"</c> or <c>"ar"</c>).</summary>
   public string HtmlLang => Locale.Canonical;

   /// <summary>Gets the HTML <c>dir</c> attribute value (<c>"ltr"</c> or <c>"rtl"</c>).</summary>
   public string HtmlDir => Locale.HtmlDirection;

   /// <summary>Gets the canonical localized URL for the current page.</summary>
   public string CanonicalUrl { get; }

   /// <summary>Gets SEO alternate locale links (including <c>x-default</c>).</summary>
   public IReadOnlyList<AlternateLocaleLink> AlternateLinks { get; }

   /// <summary>Gets the associated <see cref="ILocalizationFormatter"/>.</summary>
   public ILocalizationFormatter Formatter { get; }

   /// <summary>Gets the optional multi-tenant or site scope identifier used for runtime template overrides.</summary>
   public string? ScopeId { get; }

   /// <summary>Initializes a new <see cref="LocalizedPageContext"/>.</summary>
   public LocalizedPageContext(
      LocaleTag locale,
      string canonicalUrl,
      IReadOnlyList<AlternateLocaleLink> alternateLinks,
      ILocalizationFormatter formatter,
      string? scopeId = null)
   {
      ArgumentException.ThrowIfNullOrWhiteSpace(canonicalUrl);
      ArgumentNullException.ThrowIfNull(alternateLinks);
      ArgumentNullException.ThrowIfNull(formatter);

      Locale = locale.IsEmpty ? LocaleTag.English : locale;
      CanonicalUrl = canonicalUrl;
      AlternateLinks = alternateLinks;
      Formatter = formatter;
      ScopeId = string.IsNullOrWhiteSpace(scopeId) ? null : scopeId;
   }

   /// <summary>Formats a localized HTML-escaped string for <paramref name="key"/> in the page's <see cref="Locale"/>.</summary>
   public string Format(
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      TextEscapeMode escapeMode = TextEscapeMode.Html)
      => Formatter.Format(Locale.Canonical.AsSpan(), key, arguments, escapeMode, ScopeId is null ? [] : ScopeId.AsSpan());

   /// <summary>Writes a localized HTML-escaped UTF-8 message directly into <paramref name="writer"/> using the page's <see cref="Locale"/>.</summary>
   public bool WriteHtmlSafeUtf8(
      IBufferWriter<byte> writer,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      bool isAttribute = false)
      => HtmlEscapedLocalizationWriter.WriteHtmlSafeUtf8(
         writer,
         Formatter,
         Locale,
         key,
         arguments,
         isAttribute,
         ScopeId is null ? [] : ScopeId.AsSpan());
}
