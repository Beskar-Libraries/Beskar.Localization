using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Tests;

public sealed class LocaleTagExhaustiveTests
{
   [Test]
   [Arguments("en", "en", "en", "en", "", "")]
   [Arguments("EN", "en", "en", "en", "", "")]
   [Arguments("gsw", "gsw", "gsw", "gsw", "", "")]
   [Arguments("abcdefgh", "abcdefgh", "abcdefgh", "abcdefgh", "", "")]
   [Arguments("en-us", "en-US", "en-us", "en", "", "US")]
   [Arguments("en_US", "en-US", "en-us", "en", "", "US")]
   [Arguments("  de_at\t", "de-AT", "de-at", "de", "", "AT")]
   [Arguments("es-419", "es-419", "es-419", "es", "", "419")]
   [Arguments("ar_001", "ar-001", "ar-001", "ar", "", "001")]
   [Arguments("zh-hans", "zh-Hans", "zh-hans", "zh", "Hans", "")]
   [Arguments("ZH_HANT_tw", "zh-Hant-TW", "zh-hant-tw", "zh", "Hant", "TW")]
   [Arguments("sr_cyrl_rs", "sr-Cyrl-RS", "sr-cyrl-rs", "sr", "Cyrl", "RS")]
   [Arguments("de-CH-1901", "de-CH-1901", "de-ch-1901", "de", "", "CH")]
   [Arguments("ca-ES-VALENCIA", "ca-ES-valencia", "ca-es-valencia", "ca", "", "ES")]
   [Arguments("sl-rozaj-biske", "sl-rozaj-biske", "sl-rozaj-biske", "sl", "", "")]
   [Arguments("en-u-ca-gregory", "en-u-ca-gregory", "en-u-ca-gregory", "en", "", "")]
   [Arguments("de-U-CO-PHONEBK-KN-TRUE", "de-u-co-phonebk-kn-true", "de-u-co-phonebk-kn-true", "de", "", "")]
   [Arguments("en-t-ja", "en-t-ja", "en-t-ja", "en", "", "")]
   [Arguments("X-A", "x-a", "x-a", "x", "", "")]
   [Arguments("x-custom-1-2", "x-custom-1-2", "x-custom-1-2", "x", "", "")]
   [Arguments("en-US-x-twain", "en-US-x-twain", "en-us-x-twain", "en", "", "US")]
   [Arguments("en-x-1-b-2", "en-x-1-b-2", "en-x-1-b-2", "en", "", "")]
   [Arguments("qps-ploc", "qps-Ploc", "qps-ploc", "qps", "Ploc", "")]
   [Arguments("qps-plocm", "qps-plocm", "qps-plocm", "qps", "", "")]
   [Arguments("en-xa", "en-XA", "en-xa", "en", "", "XA")]
   [Arguments("ar-xb", "ar-XB", "ar-xb", "ar", "", "XB")]
   [Arguments("ab-cd-ef-gh-ij-kl-mn-op", "ab-CD-ef-gh-ij-kl-mn-op", "ab-cd-ef-gh-ij-kl-mn-op", "ab", "", "CD")]
   [Arguments("abcdefgh-12345678-abcdefgh-12345678-abcdefgh-12345678-abcdefg-12", "abcdefgh-12345678-abcdefgh-12345678-abcdefgh-12345678-abcdefg-12", "abcdefgh-12345678-abcdefgh-12345678-abcdefgh-12345678-abcdefg-12", "abcdefgh", "", "")]
   public async Task CanonicalizesValidBcp47TagsAndExtractsSubtags(
      string raw,
      string expectedCanonical,
      string expectedNormalized,
      string expectedLanguage,
      string expectedScript,
      string expectedRegion)
   {
      var ok = LocaleTag.TryParse(raw, CultureInfo.InvariantCulture, out var tag);

      await Assert.That(ok).IsTrue();
      await Assert.That(tag.IsEmpty).IsFalse();
      await Assert.That(tag.Canonical).IsEqualTo(expectedCanonical);
      await Assert.That(tag.Normalized).IsEqualTo(expectedNormalized);
      await Assert.That(tag.Language.ToString()).IsEqualTo(expectedLanguage);
      await Assert.That(tag.Script.ToString()).IsEqualTo(expectedScript);
      await Assert.That(tag.Region.ToString()).IsEqualTo(expectedRegion);
   }

   [Test]
   [Arguments("")]
   [Arguments("   ")]
   [Arguments("\t")]
   [Arguments("a")]
   [Arguments("x")]
   [Arguments("i-klingon")]
   [Arguments("12")]
   [Arguments("123")]
   [Arguments("1a")]
   [Arguments("a1")]
   [Arguments("abcdefghi")]
   [Arguments("en-")]
   [Arguments("-en")]
   [Arguments("_en")]
   [Arguments("en_")]
   [Arguments("en--US")]
   [Arguments("en__US")]
   [Arguments("en-_US")]
   [Arguments("en-123456789")]
   [Arguments("en-u")]
   [Arguments("en-t")]
   [Arguments("en-x")]
   [Arguments("en-u-x-custom")]
   [Arguments("en-a-b-val")]
   [Arguments("a-b-c-d-e-f-g-h-i")]
   [Arguments("en-US-1-2-3-4-5-6-7")]
   [Arguments("en\r")]
   [Arguments("en\n")]
   [Arguments("\ren")]
   [Arguments("\nen")]
   [Arguments("en\0")]
   [Arguments("en\v")]
   [Arguments("en\f")]
   [Arguments("en\u007F")]
   [Arguments("en-US\r\nX-Injected: 1")]
   [Arguments("en-ü")]
   [Arguments("en US")]
   [Arguments("en/US")]
   [Arguments("en;q=0.9")]
   [Arguments("abcdefgh-12345678-abcdefgh-12345678-abcdefgh-12345678-abcdefgh-12")]
   public async Task RejectsMalformedOrUnsafeBcp47Tags(string invalid)
   {
      var okStr = LocaleTag.TryParse(invalid, CultureInfo.InvariantCulture, out var tagStr);
      var okSpan = LocaleTag.TryParse(invalid.AsSpan(), out var tagSpan);

      await Assert.That(okStr).IsFalse();
      await Assert.That(tagStr.IsEmpty).IsTrue();
      await Assert.That(okSpan).IsFalse();
      await Assert.That(tagSpan.IsEmpty).IsTrue();
   }

   [Test]
   public async Task ThrowsExpectedExceptionsFromParseOverloads()
   {
      await Assert.That(() => LocaleTag.Parse((string)null!)).Throws<ArgumentNullException>();
      await Assert.That(() => LocaleTag.Parse((string)null!, CultureInfo.InvariantCulture)).Throws<ArgumentNullException>();
      await Assert.That(() => LocaleTag.Parse("not_a_valid_bcp47_subtag_waytoolong")).Throws<FormatException>();
      await Assert.That(() => LocaleTag.Parse("en-u".AsSpan(), CultureInfo.InvariantCulture)).Throws<FormatException>();
      await Assert.That(LocaleTag.TryParse((string?)null, out var nullOut)).IsFalse();
      await Assert.That(nullOut.IsEmpty).IsTrue();
   }

   [Test]
   [Arguments("ar", TextDirection.RightToLeft, "rtl")]
   [Arguments("ar-EG", TextDirection.RightToLeft, "rtl")]
   [Arguments("he", TextDirection.RightToLeft, "rtl")]
   [Arguments("iw", TextDirection.RightToLeft, "rtl")]
   [Arguments("fa", TextDirection.RightToLeft, "rtl")]
   [Arguments("ur", TextDirection.RightToLeft, "rtl")]
   [Arguments("ps", TextDirection.RightToLeft, "rtl")]
   [Arguments("sd", TextDirection.RightToLeft, "rtl")]
   [Arguments("yi", TextDirection.RightToLeft, "rtl")]
   [Arguments("dv", TextDirection.RightToLeft, "rtl")]
   [Arguments("ug", TextDirection.RightToLeft, "rtl")]
   [Arguments("ckb", TextDirection.RightToLeft, "rtl")]
   [Arguments("ku", TextDirection.RightToLeft, "rtl")]
   [Arguments("syr", TextDirection.RightToLeft, "rtl")]
   [Arguments("nqo", TextDirection.RightToLeft, "rtl")]
   [Arguments("az-Arab", TextDirection.RightToLeft, "rtl")]
   [Arguments("en-Hebr", TextDirection.RightToLeft, "rtl")]
   [Arguments("en-Syrc", TextDirection.RightToLeft, "rtl")]
   [Arguments("en-Thaa", TextDirection.RightToLeft, "rtl")]
   [Arguments("en-Nkoo", TextDirection.RightToLeft, "rtl")]
   [Arguments("en-Adlm", TextDirection.RightToLeft, "rtl")]
   [Arguments("en-Mand", TextDirection.RightToLeft, "rtl")]
   [Arguments("qps-plocm", TextDirection.RightToLeft, "rtl")]
   [Arguments("ar-xb", TextDirection.RightToLeft, "rtl")]
   [Arguments("ar-Latn", TextDirection.LeftToRight, "ltr")]
   [Arguments("he-Latn", TextDirection.LeftToRight, "ltr")]
   [Arguments("fa-Latn", TextDirection.LeftToRight, "ltr")]
   [Arguments("qps-ploc", TextDirection.LeftToRight, "ltr")]
   [Arguments("en-xa", TextDirection.LeftToRight, "ltr")]
   [Arguments("en-US", TextDirection.LeftToRight, "ltr")]
   [Arguments("ja-JP", TextDirection.LeftToRight, "ltr")]
   public async Task ResolvesTextDirectionForAllRtlLanguagesScriptsOverridesAndPseudoLocales(
      string rawTag,
      TextDirection expectedDirection,
      string expectedHtmlDir)
   {
      var tag = LocaleTag.Parse(rawTag, CultureInfo.InvariantCulture);

      await Assert.That(tag.Direction).IsEqualTo(expectedDirection);
      await Assert.That(tag.IsRightToLeft).IsEqualTo(expectedDirection == TextDirection.RightToLeft);
      await Assert.That(tag.HtmlDirection).IsEqualTo(expectedHtmlDir);
   }

   [Test]
   [Arguments("qps-ploc", true)]
   [Arguments("qps-plocm", true)]
   [Arguments("en-xa", true)]
   [Arguments("ar-xb", true)]
   [Arguments("QPS-PLOC", true)]
   [Arguments("en-US", false)]
   [Arguments("qps-other", false)]
   public async Task DetectsPseudoLocaleTagsAccurately(string rawTag, bool expectedPseudo)
   {
      var tag = LocaleTag.Parse(rawTag, CultureInfo.InvariantCulture);

      await Assert.That(tag.IsPseudoLocale).IsEqualTo(expectedPseudo);
   }

   [Test]
   [Arguments("zh-Hans-CN", true, "zh-Hans")]
   [Arguments("zh-Hans", true, "zh")]
   [Arguments("zh", false, "")]
   [Arguments("en-u-ca-gregory", true, "en-u-ca")]
   [Arguments("en-u-ca", true, "en")]
   [Arguments("en-x-1-b", true, "en")]
   [Arguments("en-x-foo-bar", true, "en-x-foo")]
   [Arguments("en-x-foo", true, "en")]
   [Arguments("x-a", false, "")]
   [Arguments("x-a-b", false, "")]
   [Arguments("x-ab-cd", true, "x-ab")]
   [Arguments("x-ab", false, "")]
   public async Task ComputesConsistentHasParentAndGetParentChains(string rawTag, bool expectedHasParent, string expectedParentCanonical)
   {
      var tag = LocaleTag.Parse(rawTag, CultureInfo.InvariantCulture);
      var parent = tag.GetParent();

      await Assert.That(tag.HasParent).IsEqualTo(expectedHasParent);
      await Assert.That(parent.IsEmpty).IsEqualTo(!expectedHasParent);
      await Assert.That(parent.Canonical).IsEqualTo(expectedParentCanonical);
   }

   [Test]
   public async Task SupportsEqualityHashingComparisonAndAllFormatSpecifiers()
   {
      var a = LocaleTag.Parse("de_AT", CultureInfo.InvariantCulture);
      var b = LocaleTag.Parse("DE-at", CultureInfo.InvariantCulture);
      var c = LocaleTag.Parse("en-US", CultureInfo.InvariantCulture);

      await Assert.That(a == b).IsTrue();
      await Assert.That(a != c).IsTrue();
      await Assert.That(a.Equals((object)b)).IsTrue();
      await Assert.That(a.Equals((object)"de-AT")).IsFalse();
      await Assert.That(a.GetHashCode()).IsEqualTo(b.GetHashCode());
      await Assert.That(a.CompareTo(b)).IsEqualTo(0);
      await Assert.That(a.CompareTo(c)).IsLessThan(0);
      await Assert.That(c.CompareTo(a)).IsGreaterThan(0);

      await Assert.That(a.ToString()).IsEqualTo("de-AT");
      await Assert.That(a.ToString("l", CultureInfo.InvariantCulture)).IsEqualTo("de-at");
      await Assert.That(a.ToString("L", CultureInfo.InvariantCulture)).IsEqualTo("de-AT");
      await Assert.That(a.ToString("lower", CultureInfo.InvariantCulture)).IsEqualTo("de-at");
      await Assert.That(a.ToString("LOWER", CultureInfo.InvariantCulture)).IsEqualTo("de-at");
      await Assert.That(a.ToString("other", CultureInfo.InvariantCulture)).IsEqualTo("de-AT");

      var exactChar = new char[5];
      var exactUtf8 = new byte[5];
      var shortChar = new char[4];
      var shortUtf8 = new byte[4];

      await Assert.That(a.TryFormat(exactChar, out var cLen, "lower", CultureInfo.InvariantCulture)).IsTrue();
      await Assert.That(cLen).IsEqualTo(5);
      await Assert.That(new string(exactChar)).IsEqualTo("de-at");

      await Assert.That(a.TryFormat(exactUtf8, out var uLen, "l", CultureInfo.InvariantCulture)).IsTrue();
      await Assert.That(uLen).IsEqualTo(5);
      await Assert.That(Encoding.ASCII.GetString(exactUtf8)).IsEqualTo("de-at");

      await Assert.That(a.TryFormat(shortChar, out var sCLen, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture)).IsFalse();
      await Assert.That(sCLen).IsEqualTo(0);
      await Assert.That(a.TryFormat(shortUtf8, out var sULen, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture)).IsFalse();
      await Assert.That(sULen).IsEqualTo(0);
   }

   [Test]
   [Arguments("zh-cn", "zh-hans")]
   [Arguments("zh-sg", "zh-hans")]
   [Arguments("zh-tw", "zh-hant")]
   [Arguments("zh-hk", "zh-hant")]
   [Arguments("zh-mo", "zh-hant")]
   [Arguments("zh-hans-cn", "zh-cn")]
   [Arguments("zh-hant-tw", "zh-tw")]
   [Arguments("iw", "he")]
   [Arguments("in", "id")]
   [Arguments("no", "nb")]
   [Arguments("nb", "no")]
   [Arguments("tl", "fil")]
   [Arguments("fil", "tl")]
   [Arguments("sr-rs", "sr-cyrl")]
   [Arguments("sr-me", "sr-latn")]
   [Arguments("en-us", "")]
   public async Task MapsAllLikelySubtagAliasesInLocaleTagNormalizer(string input, string expectedAlias)
   {
      var alias = LocaleTagNormalizer.GetLikelySubtagAlias(input.AsSpan());

      await Assert.That(alias.ToString()).IsEqualTo(expectedAlias);
   }

   [Test]
   public async Task NormalizesAndExtractsPrimaryLanguageAndParentsInLocaleTagNormalizer()
   {
      var dst = new char[64];
      var tiny = new char[2];

      await Assert.That(LocaleTagNormalizer.TryNormalize("  ZH_Hans_CN\t".AsSpan(), dst, out var cLen)).IsTrue();
      await Assert.That(new string(dst, 0, cLen)).IsEqualTo("zh-hans-cn");

      await Assert.That(LocaleTagNormalizer.TryNormalizeUtf8("  DE_ch  "u8, dst, out var uLen)).IsTrue();
      await Assert.That(new string(dst, 0, uLen)).IsEqualTo("de-ch");

      await Assert.That(LocaleTagNormalizer.TryNormalize("en-US".AsSpan(), tiny, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalizeUtf8("en-US"u8, tiny, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalize("".AsSpan(), dst, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalizeUtf8(""u8, dst, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalize("en\x7F".AsSpan(), dst, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalizeUtf8("en\x80"u8, dst, out _)).IsFalse();

      await Assert.That(LocaleTagNormalizer.GetPrimaryLanguage("  zh-Hans-CN ".AsSpan()).ToString()).IsEqualTo("zh");
      await Assert.That(LocaleTagNormalizer.GetPrimaryLanguage("de_AT".AsSpan()).ToString()).IsEqualTo("de");
      await Assert.That(LocaleTagNormalizer.GetPrimaryLanguage("en".AsSpan()).ToString()).IsEqualTo("en");
      await Assert.That(LocaleTagNormalizer.GetParent("en-u-ca-gregory".AsSpan()).ToString()).IsEqualTo("en-u-ca");
      await Assert.That(LocaleTagNormalizer.GetParent("en-u-ca".AsSpan()).ToString()).IsEqualTo("en");
      await Assert.That(LocaleTagNormalizer.GetParent("en".AsSpan()).IsEmpty).IsTrue();
      await Assert.That(LocaleTagNormalizer.GetParent("x-a".AsSpan()).IsEmpty).IsTrue();
   }
}
