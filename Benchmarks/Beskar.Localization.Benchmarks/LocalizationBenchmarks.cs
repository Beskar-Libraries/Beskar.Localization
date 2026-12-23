using System.Buffers;
using System.Globalization;
using BenchmarkDotNet.Attributes;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;
using Beskar.Localization.Plurals;

namespace Beskar.Localization.Benchmarks;

/// <summary>
/// BenchmarkDotNet suite measuring compile-time formatting, UTF-8 streaming, CLDR plural selection,
/// and RFC 9110 <c>Accept-Language</c> span negotiation against a dictionary + <c>string.Format</c> baseline.
/// </summary>
[MemoryDiagnoser]
public class LocalizationBenchmarks
{
   private const string AcceptLanguageChar = "fr-CH, fr;q=0.9, de-AT;q=0.8, en;q=0.7, *;q=0.5";

   private static readonly byte[] AcceptLanguageUtf8 = "fr-CH, fr;q=0.9, de-AT;q=0.8, en;q=0.7, *;q=0.5"u8.ToArray();

   private readonly ArrayBufferWriter<char> _charWriter = new(256);
   private readonly ArrayBufferWriter<byte> _utf8Writer = new(256);
   private readonly LocaleTag[] _supported =
   [
      LocaleTag.Parse("en", CultureInfo.InvariantCulture),
      LocaleTag.Parse("de", CultureInfo.InvariantCulture),
      LocaleTag.Parse("pl", CultureInfo.InvariantCulture)
   ];
   private readonly LocaleTag _defaultLocale = LocaleTag.Parse("en", CultureInfo.InvariantCulture);
   private readonly Dictionary<string, Dictionary<string, string>> _dictBaseline = new(StringComparer.OrdinalIgnoreCase)
   {
      ["de"] = new(StringComparer.Ordinal)
      {
         ["greeting"] = "Hallo, {0}!",
         ["static_error"] = "Ihre Sitzung oder Ihr Zugriffstoken ist ungültig oder abgelaufen."
      }
   };

   /// <summary>Measures compile-time UTF-16 <see cref="IBufferWriter{T}"/> formatting with one placeholder.</summary>
   [Benchmark]
   public int CompiledGreetingCharBufferWriter()
   {
      _charWriter.ResetWrittenCount();
      BenchMessages.WriteGreeting(_charWriter, BenchMessages.Locale.De, "Marvin");
      return _charWriter.WrittenCount;
   }

   /// <summary>Measures compile-time UTF-8 <see cref="IBufferWriter{T}"/> formatting with one placeholder.</summary>
   [Benchmark]
   public int CompiledGreetingUtf8BufferWriter()
   {
      _utf8Writer.ResetWrittenCount();
      BenchMessages.WriteGreetingUtf8(_utf8Writer, BenchMessages.Locale.De, "Marvin");
      return _utf8Writer.WrittenCount;
   }

   /// <summary>Measures compile-time parameterless static literal lookup.</summary>
   [Benchmark]
   public string CompiledStaticLiteralZeroAlloc()
      => BenchMessages.FormatStaticError(BenchMessages.Locale.De);

   /// <summary>Measures traditional dictionary lookup plus <see cref="string.Format(IFormatProvider?, string, object?)"/>.</summary>
   [Benchmark]
   public string BaselineDictionaryStringFormat()
      => string.Format(CultureInfo.InvariantCulture, _dictBaseline["de"]["greeting"], "Marvin");

   /// <summary>Measures compile-time Polish 4-category CLDR plural formatting directly to UTF-8.</summary>
   [Benchmark]
   public int CompiledPolishPluralUtf8()
   {
      _utf8Writer.ResetWrittenCount();
      BenchMessages.WriteCartItemsUtf8(_utf8Writer, BenchMessages.Locale.Pl, 23);
      return _utf8Writer.WrittenCount;
   }

   /// <summary>Measures RFC 9110 <c>Accept-Language</c> span negotiation over UTF-16 characters.</summary>
   [Benchmark]
   public LocaleTag AcceptLanguageNegotiateChar()
      => AcceptLanguageNegotiator.Negotiate(AcceptLanguageChar.AsSpan(), _supported, _defaultLocale);

   /// <summary>Measures RFC 9110 <c>Accept-Language</c> span negotiation over raw UTF-8 header bytes.</summary>
   [Benchmark]
   public LocaleTag AcceptLanguageNegotiateUtf8()
      => AcceptLanguageNegotiator.NegotiateUtf8(AcceptLanguageUtf8, _supported, _defaultLocale);

   /// <summary>Measures CLDR TR35 Polish cardinal plural category evaluation.</summary>
   [Benchmark]
   public int CldrPluralPolishCardinal()
      => (int)CldrPluralRules.SelectCardinal("pl", 23);
}
