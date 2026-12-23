using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Contracts.Interfaces;

/// <summary>
/// Polymorphic contract implemented by compile-time source-generated and runtime localization catalogs.
/// </summary>
public interface ILocalizationCatalog
{
   /// <summary>Gets the unique catalog name.</summary>
   public string CatalogName { get; }

   /// <summary>Gets the default fallback locale declared for this catalog.</summary>
   public LocaleTag DefaultLocale { get; }

   /// <summary>Gets all compiled locales supported by this catalog.</summary>
   public IReadOnlyList<LocaleTag> SupportedLocales { get; }

   /// <summary>Gets metadata descriptors for every supported locale.</summary>
   public IReadOnlyList<LocaleDescriptor> LocaleDescriptors { get; }

   /// <summary>Gets compile-time descriptors for all message keys in this catalog.</summary>
   public IReadOnlyList<CatalogKeyDescriptor> KeyDescriptors { get; }

   /// <summary>Returns whether this catalog explicitly supports <paramref name="locale"/>.</summary>
   public bool ContainsLocale(ReadOnlySpan<char> locale);

   /// <summary>Returns whether this catalog declares <paramref name="key"/>.</summary>
   public bool ContainsKey(ReadOnlySpan<char> key);

   /// <summary>Resolves <paramref name="requestedLocale"/> using aliases, custom fallbacks, BCP-47 parent tags, and <see cref="DefaultLocale"/>.</summary>
   public LocaleTag ResolveLocale(ReadOnlySpan<char> requestedLocale);

   /// <summary>Negotiates the best supported locale from an RFC 9110 <c>Accept-Language</c> character span.</summary>
   public LocaleTag NegotiateAcceptLanguage(ReadOnlySpan<char> acceptLanguageHeader);

   /// <summary>Negotiates the best supported locale from an RFC 9110 <c>Accept-Language</c> UTF-8 byte span.</summary>
   public LocaleTag NegotiateAcceptLanguage(ReadOnlySpan<byte> acceptLanguageHeaderUtf8);

   /// <summary>Writes the localized message for <paramref name="key"/> in <paramref name="locale"/> directly into <paramref name="writer"/>.</summary>
   public bool TryFormat(ReadOnlySpan<char> locale, ReadOnlySpan<char> key, IBufferWriter<char> writer);

   /// <summary>Writes the localized UTF-8 message for <paramref name="key"/> in <paramref name="locale"/> directly into <paramref name="writer"/>.</summary>
   public bool TryFormatUtf8(ReadOnlySpan<char> locale, ReadOnlySpan<char> key, IBufferWriter<byte> writer);

   /// <summary>Writes the localized message for <paramref name="key"/> with zero-boxing dynamic arguments directly into <paramref name="writer"/>.</summary>
   public bool TryFormat(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer);

   /// <summary>Writes the localized UTF-8 message for <paramref name="key"/> with zero-boxing dynamic arguments directly into <paramref name="writer"/>.</summary>
   public bool TryFormatUtf8(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<byte> writer);

   /// <summary>Attempts to retrieve the raw ICU or plain template string for <paramref name="key"/> in <paramref name="locale"/>.</summary>
   public bool TryGetRawTemplate(ReadOnlySpan<char> locale, ReadOnlySpan<char> key, [NotNullWhen(true)] out string? template);

   /// <summary>Returns the localized string for <paramref name="key"/> in <paramref name="locale"/>, falling back cleanly when missing.</summary>
   public string GetString(ReadOnlySpan<char> locale, ReadOnlySpan<char> key);

   /// <summary>Returns translation coverage metrics for all locales in this catalog.</summary>
   public CatalogCoverageReport GetCoverageReport();
}
