using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Tests;

public sealed class AcceptLanguageNegotiatorExhaustiveTests
{
   private static readonly LocaleTag[] StandardSupported =
   [
      LocaleTag.Parse("en", CultureInfo.InvariantCulture),
      LocaleTag.Parse("de", CultureInfo.InvariantCulture),
      LocaleTag.Parse("fr", CultureInfo.InvariantCulture),
      LocaleTag.Parse("fr-CA", CultureInfo.InvariantCulture),
      LocaleTag.Parse("zh-Hans", CultureInfo.InvariantCulture),
      LocaleTag.Parse("zh-Hant", CultureInfo.InvariantCulture),
      LocaleTag.Parse("he", CultureInfo.InvariantCulture),
      LocaleTag.Parse("id", CultureInfo.InvariantCulture),
      LocaleTag.Parse("nb", CultureInfo.InvariantCulture),
      LocaleTag.Parse("fil", CultureInfo.InvariantCulture),
      LocaleTag.Parse("sr-Cyrl", CultureInfo.InvariantCulture),
      LocaleTag.Parse("sr-Latn", CultureInfo.InvariantCulture)
   ];

   [Test]
   [Arguments("de", "de")]
   [Arguments("DE", "de")]
   [Arguments("de_AT", "de")]
   [Arguments("*", "en")]
   [Arguments("zh-CN", "zh-Hans")]
   [Arguments("zh-SG", "zh-Hans")]
   [Arguments("zh-TW", "zh-Hant")]
   [Arguments("zh-HK", "zh-Hant")]
   [Arguments("zh-MO", "zh-Hant")]
   [Arguments("iw", "he")]
   [Arguments("in", "id")]
   [Arguments("no", "nb")]
   [Arguments("tl", "fil")]
   [Arguments("sr-RS", "sr-Cyrl")]
   [Arguments("sr-ME", "sr-Latn")]
   public async Task ResolvesFastPathSingleRangeAndLikelySubtagAliases(string header, string expectedCanonical)
   {
      var resolvedChar = AcceptLanguageNegotiator.Negotiate(header.AsSpan(), StandardSupported, StandardSupported[0]);
      var resolvedUtf8 = AcceptLanguageNegotiator.NegotiateUtf8(Encoding.ASCII.GetBytes(header), StandardSupported, StandardSupported[0]);

      await Assert.That(resolvedChar.Canonical).IsEqualTo(expectedCanonical);
      await Assert.That(resolvedUtf8).IsEqualTo(resolvedChar);
   }

   [Test]
   [Arguments("de;q=1, en;q=0.5", "de")]
   [Arguments("de;q=1.0, en;q=0.5", "de")]
   [Arguments("de;q=1.00, en;q=0.5", "de")]
   [Arguments("de;q=1.000, en;q=0.5", "de")]
   [Arguments("de;Q=0.8, en;q=0.5", "de")]
   [Arguments("de;q=0.05, en;q=0.005", "de")]
   [Arguments("de;foo=bar;q=0.9, en;q=0.5", "de")]
   [Arguments("de;q=0, en;q=0.5", "en")]
   [Arguments("de;q=0.0, en;q=0.5", "en")]
   [Arguments("de;q=0.00, en;q=0.5", "en")]
   [Arguments("de;q=0.000, en;q=0.5", "en")]
   [Arguments("de;q=1., en;q=0.5", "en")]
   [Arguments("de;q=0., en;q=0.5", "en")]
   [Arguments("de;q=1.001, en;q=0.5", "en")]
   [Arguments("de;q=2, en;q=0.5", "en")]
   [Arguments("de;q=-0.5, en;q=0.5", "en")]
   [Arguments("de;q=+0.5, en;q=0.5", "en")]
   [Arguments("de;q=0.1234, en;q=0.5", "en")]
   [Arguments("de;q=abc, en;q=0.5", "en")]
   [Arguments("de;q, en;q=0.5", "en")]
   [Arguments("de;q=0.9;q=0.8, en;q=0.5", "en")]
   [Arguments(",,, de;q=0.7 ,,, en;q=0.5", "de")]
   [Arguments("de\t;q=0.9, en;q=0.5", "de")]
   public async Task EvaluatesRfc9110QualityParameterBoundaries(string header, string expectedCanonical)
   {
      var actual = AcceptLanguageNegotiator.Negotiate(header.AsSpan(), StandardSupported, StandardSupported[0]);

      await Assert.That(actual.Canonical).IsEqualTo(expectedCanonical);
   }

   [Test]
   public async Task EnforcesSpecificityHierarchyAtEqualQualityAndHigherQualityOverride()
   {
      LocaleTag[] supported =
      [
         LocaleTag.Parse("en-US", CultureInfo.InvariantCulture),
         LocaleTag.Parse("de", CultureInfo.InvariantCulture),
         LocaleTag.Parse("fr", CultureInfo.InvariantCulture),
         LocaleTag.Parse("es", CultureInfo.InvariantCulture),
         LocaleTag.Parse("it", CultureInfo.InvariantCulture),
         LocaleTag.Parse("pl", CultureInfo.InvariantCulture)
      ];

      KeyValuePair<string, string>[] aliases = [new("gsw", "de")];
      KeyValuePair<string, string>[] fallbacks = [new("ca-ad", "es")];

      var exactBeatsAlias = AcceptLanguageNegotiator.Negotiate("gsw;q=0.8, fr;q=0.8", supported, supported[0], aliases, fallbacks);
      var aliasBeatsFallback = AcceptLanguageNegotiator.Negotiate("ca-AD;q=0.8, gsw;q=0.8", supported, supported[0], aliases, fallbacks);
      var fallbackBeatsParent = AcceptLanguageNegotiator.Negotiate("it-CH;q=0.8, ca-AD;q=0.8", supported, supported[0], aliases, fallbacks);
      var parentBeatsPrefix = AcceptLanguageNegotiator.Negotiate("en;q=0.8, it-CH;q=0.8", supported, supported[0], aliases, fallbacks);
      var prefixBeatsWildcard = AcceptLanguageNegotiator.Negotiate("*;q=0.8, en;q=0.8", supported, supported[0], aliases, fallbacks);
      var higherQualityWins = AcceptLanguageNegotiator.Negotiate("en;q=0.9, fr;q=0.8", supported, supported[0], aliases, fallbacks);

      await Assert.That(exactBeatsAlias.Canonical).IsEqualTo("fr");
      await Assert.That(aliasBeatsFallback.Canonical).IsEqualTo("de");
      await Assert.That(fallbackBeatsParent.Canonical).IsEqualTo("es");
      await Assert.That(parentBeatsPrefix.Canonical).IsEqualTo("it");
      await Assert.That(prefixBeatsWildcard.Canonical).IsEqualTo("en-US");
      await Assert.That(higherQualityWins.Canonical).IsEqualTo("en-US");
   }

   [Test]
   public async Task HandlesAliasExclusionAndMultiSiblingPrefixExtensionExclusion()
   {
      LocaleTag[] supported =
      [
         LocaleTag.Parse("en-US", CultureInfo.InvariantCulture),
         LocaleTag.Parse("en-GB", CultureInfo.InvariantCulture),
         LocaleTag.Parse("en-AU", CultureInfo.InvariantCulture),
         LocaleTag.Parse("de", CultureInfo.InvariantCulture)
      ];

      KeyValuePair<string, string>[] aliases = [new("gsw", "de")];

      var aliasExcluded = AcceptLanguageNegotiator.Negotiate("gsw;q=0, *;q=0.5", supported, supported[3], aliases);
      var twoSiblingsExcluded = AcceptLanguageNegotiator.Negotiate("en-US;q=0, en-GB;q=0, en;q=0.9, de;q=0.5", supported, supported[3]);
      var allSiblingsExcluded = AcceptLanguageNegotiator.Negotiate("en-US;q=0, en-GB;q=0, en-AU;q=0, en;q=0.9, de;q=0.5", supported, supported[3]);

      await Assert.That(aliasExcluded.Canonical).IsEqualTo("en-US");
      await Assert.That(twoSiblingsExcluded.Canonical).IsEqualTo("en-AU");
      await Assert.That(allSiblingsExcluded.Canonical).IsEqualTo("de");
   }

   [Test]
   public async Task SupportsMoreThanSixtyFourSupportedLocalesUsingHeapTrackingPath()
   {
      var supported = new LocaleTag[72];

      for (var i = 0; i < supported.Length; i++)
      {
         var suffix = (100 + i).ToString(CultureInfo.InvariantCulture);
         supported[i] = LocaleTag.Parse($"en-{suffix}", CultureInfo.InvariantCulture);
      }

      var result = AcceptLanguageNegotiator.Negotiate("en-100;q=0, en-170;q=0.9, en-101;q=0.5", supported, supported[0]);

      await Assert.That(result.Canonical).IsEqualTo("en-170");
   }

   [Test]
   public async Task EnforcesMaxRangesSixtyFourBoundaryWhileIgnoringEmptyCommaItems()
   {
      var sb = new StringBuilder();

      for (var i = 0; i < 63; i++)
      {
         sb.Append("xx-").Append((100 + i).ToString(CultureInfo.InvariantCulture)).Append(";q=0.1, , ");
      }

      var headerWith64th = sb + "de;q=0.9";
      var headerWith65th = sb + "xx-999;q=0.1, de;q=0.9";

      var r64 = AcceptLanguageNegotiator.Negotiate(headerWith64th.AsSpan(), StandardSupported, StandardSupported[0]);
      var r65 = AcceptLanguageNegotiator.Negotiate(headerWith65th.AsSpan(), StandardSupported, StandardSupported[0]);

      await Assert.That(r64.Canonical).IsEqualTo("de");
      await Assert.That(r65.Canonical).IsEqualTo("en");
   }

   [Test]
   [Arguments("\r")]
   [Arguments("\n")]
   [Arguments("\0")]
   [Arguments("\x01")]
   [Arguments("\x1F")]
   public async Task RejectsControlCharsInCharAndUtf8Headers(string controlChar)
   {
      var header = "de" + controlChar + "en";
      var utf8 = Encoding.Latin1.GetBytes(header);

      await Assert.That(AcceptLanguageNegotiator.TryNegotiate(header.AsSpan(), StandardSupported, out _)).IsFalse();
      await Assert.That(AcceptLanguageNegotiator.TryNegotiateUtf8(utf8, StandardSupported, out _)).IsFalse();
      await Assert.That(AcceptLanguageNegotiator.ParseRanges(header.AsSpan()).Count).IsEqualTo(0);
   }

   [Test]
   public async Task RejectsEmptyInputsNonAsciiUtf8AndResolvesMultiHopCustomFallbacks()
   {
      await Assert.That(AcceptLanguageNegotiator.TryNegotiate(ReadOnlySpan<char>.Empty, StandardSupported, out _)).IsFalse();
      await Assert.That(AcceptLanguageNegotiator.TryNegotiate("de".AsSpan(), [], out _)).IsFalse();
      await Assert.That(AcceptLanguageNegotiator.TryNegotiateUtf8(ReadOnlySpan<byte>.Empty, StandardSupported, out _)).IsFalse();
      await Assert.That(AcceptLanguageNegotiator.TryNegotiateUtf8("de"u8, [], out _)).IsFalse();
      await Assert.That(AcceptLanguageNegotiator.TryNegotiateUtf8("de-\x80"u8, StandardSupported, out _)).IsFalse();
      await Assert.That(AcceptLanguageNegotiator.TryNegotiateUtf8("de\x7F"u8, StandardSupported, out _)).IsFalse();

      KeyValuePair<string, string>[] sevenHopChain =
      [
         new("x-a", "x-b"),
         new("x-b", "x-c"),
         new("x-c", "x-d"),
         new("x-d", "x-e"),
         new("x-e", "x-f"),
         new("x-f", "x-g"),
         new("x-g", "de")
      ];

      KeyValuePair<string, string>[] tenHopChain =
      [
         new("x-a", "x-b"),
         new("x-b", "x-c"),
         new("x-c", "x-d"),
         new("x-d", "x-e"),
         new("x-e", "x-f"),
         new("x-f", "x-g"),
         new("x-g", "x-h"),
         new("x-h", "x-i"),
         new("x-i", "x-j"),
         new("x-j", "de")
      ];

      var okSeven = AcceptLanguageNegotiator.TryResolveLocale("x-a", StandardSupported, out var resolvedSeven, customFallbacks: sevenHopChain);
      var okTen = AcceptLanguageNegotiator.TryResolveLocale("x-a", StandardSupported, out _, customFallbacks: tenHopChain);

      await Assert.That(okSeven).IsTrue();
      await Assert.That(resolvedSeven.Canonical).IsEqualTo("de");
      await Assert.That(okTen).IsFalse();
   }

   [Test]
   public async Task ResolvesAliasChainedToCustomFallbackParentFallbackAndGuardedCycles()
   {
      KeyValuePair<string, string>[] aliasToRegion = [new("gsw", "de-ch")];
      KeyValuePair<string, string>[] regionFallback = [new("de-ch", "de")];
      KeyValuePair<string, string>[] chainedAliases = [new("x-one", "x-two"), new("x-two", "fr")];
      KeyValuePair<string, string>[] cyclicAlias = [new("x-a", "x-b")];
      KeyValuePair<string, string>[] cyclicFallback = [new("x-b", "x-a")];

      var okAliasFallback = AcceptLanguageNegotiator.TryResolveLocale("gsw", StandardSupported, out var resAliasFallback, aliasToRegion, regionFallback);
      var okAliasParent = AcceptLanguageNegotiator.TryResolveLocale("gsw", StandardSupported, out var resAliasParent, aliasToRegion);
      var okChainedAlias = AcceptLanguageNegotiator.TryResolveLocale("x-one", StandardSupported, out var resChainedAlias, chainedAliases);
      var okCrossCycle = AcceptLanguageNegotiator.TryResolveLocale("x-a", StandardSupported, out _, cyclicAlias, cyclicFallback);

      await Assert.That(okAliasFallback).IsTrue();
      await Assert.That(resAliasFallback.Canonical).IsEqualTo("de");
      await Assert.That(okAliasParent).IsTrue();
      await Assert.That(resAliasParent.Canonical).IsEqualTo("de");
      await Assert.That(okChainedAlias).IsTrue();
      await Assert.That(resChainedAlias.Canonical).IsEqualTo("fr");
      await Assert.That(okCrossCycle).IsFalse();
   }

   [Test]
   public async Task CapsParseRangesAtSixtyFourAndPreservesOriginalOrderWithInvalidItems()
   {
      var parsedWithInvalid = AcceptLanguageNegotiator.ParseRanges("invalid_123456789;q=0.9, de-at;q=0.7, fr;q=0.7, *;q=0.2");

      await Assert.That(parsedWithInvalid.Count).IsEqualTo(3);
      await Assert.That(parsedWithInvalid[0].Tag).IsEqualTo("de-AT");
      await Assert.That(parsedWithInvalid[0].OriginalIndex).IsEqualTo(1);
      await Assert.That(parsedWithInvalid[1].Tag).IsEqualTo("fr");
      await Assert.That(parsedWithInvalid[1].OriginalIndex).IsEqualTo(2);
      await Assert.That(parsedWithInvalid[2].IsWildcard).IsTrue();

      var many = string.Join(", ", Enumerable.Range(0, 80).Select(static i => $"en-{100 + i};q=0.5"));
      var capped = AcceptLanguageNegotiator.ParseRanges(many.AsSpan());

      await Assert.That(capped.Count).IsEqualTo(AcceptLanguageNegotiator.MaxRanges);
      await Assert.That(AcceptLanguageNegotiator.ParseRanges(ReadOnlySpan<char>.Empty).Count).IsEqualTo(0);
   }
}
