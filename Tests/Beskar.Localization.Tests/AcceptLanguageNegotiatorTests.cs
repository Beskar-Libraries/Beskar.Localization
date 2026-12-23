using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Tests;

public sealed class AcceptLanguageNegotiatorTests
{
   private static readonly LocaleTag[] Supported =
   [
      LocaleTag.Parse("en", CultureInfo.InvariantCulture),
      LocaleTag.Parse("de", CultureInfo.InvariantCulture),
      LocaleTag.Parse("fr", CultureInfo.InvariantCulture),
      LocaleTag.Parse("fr-CA", CultureInfo.InvariantCulture),
      LocaleTag.Parse("zh-Hans", CultureInfo.InvariantCulture),
      LocaleTag.Parse("zh-Hant", CultureInfo.InvariantCulture),
      LocaleTag.Parse("pl", CultureInfo.InvariantCulture)
   ];

   [Test]
   public async Task NegotiatesHighestWeightedLocaleAndRespectsOrderTieBreaking()
   {
      var result1 = AcceptLanguageNegotiator.Negotiate("es;q=0.9, pl;q=0.8, de;q=0.8", Supported, Supported[0]);
      var result2 = AcceptLanguageNegotiator.Negotiate("de-AT;q=0.7, pl;q=0.9", Supported, Supported[0]);

      await Assert.That(result1.Canonical).IsEqualTo("pl");
      await Assert.That(result2.Canonical).IsEqualTo("pl");
   }

   [Test]
   public async Task NegotiatesUtf8ByteHeaderIdenticallyToCharHeader()
   {
      var header = "it;q=0.9, de-AT;q=0.85, en;q=0.5";
      var utf8 = Encoding.UTF8.GetBytes(header);

      var fromChar = AcceptLanguageNegotiator.Negotiate(header.AsSpan(), Supported, Supported[0]);
      var fromUtf8 = AcceptLanguageNegotiator.NegotiateUtf8(utf8, Supported, Supported[0]);

      await Assert.That(fromChar).IsEqualTo(LocaleTag.Parse("de", CultureInfo.InvariantCulture));
      await Assert.That(fromUtf8).IsEqualTo(fromChar);
   }

   [Test]
   public async Task EnforcesSpecificityAwareZeroQualityExclusions()
   {
      var allowSpecific = AcceptLanguageNegotiator.Negotiate("fr;q=0, fr-CA;q=0.9, en;q=0.5", Supported, Supported[0]);
      var excludeSpecific = AcceptLanguageNegotiator.Negotiate("fr-CA;q=0, fr;q=0.9, en;q=0.5", Supported, Supported[0]);
      var excludeAll = AcceptLanguageNegotiator.TryNegotiate("en;q=0, de;q=0, *;q=0", Supported, out _);

      await Assert.That(allowSpecific.Canonical).IsEqualTo("fr-CA");
      await Assert.That(excludeSpecific.Canonical).IsEqualTo("fr");
      await Assert.That(excludeAll).IsFalse();
   }

   [Test]
   public async Task ResolvesLikelySubtagsAndCustomFallbackChains()
   {
      var zhCn = AcceptLanguageNegotiator.Negotiate("zh-CN, en;q=0.5", Supported, Supported[0]);
      var zhTw = AcceptLanguageNegotiator.Negotiate("zh-TW, en;q=0.5", Supported, Supported[0]);

      KeyValuePair<string, string>[] fallbacks = [new("de-ch", "de")];
      KeyValuePair<string, string>[] aliases = [new("gsw", "de")];
      var swiss = AcceptLanguageNegotiator.Negotiate("gsw;q=0.9, en;q=0.5", Supported, Supported[0], aliases, fallbacks);

      await Assert.That(zhCn.Canonical).IsEqualTo("zh-Hans");
      await Assert.That(zhTw.Canonical).IsEqualTo("zh-Hant");
      await Assert.That(swiss.Canonical).IsEqualTo("de");
   }

   [Test]
   public async Task RejectsMalformedQualitiesAndControlCharacterInjection()
   {
      var malformedQ = AcceptLanguageNegotiator.Negotiate("de;q=1.5, pl;q=-0.1, fr;q=0.1234, en;q=0.5", Supported, Supported[1]);
      var injected = AcceptLanguageNegotiator.TryNegotiate("de\r\nX-Evil: 1", Supported, out _);
      var injectedUtf8 = AcceptLanguageNegotiator.TryNegotiateUtf8("de\nX-Evil: 1"u8, Supported, out _);
      var extraParams = AcceptLanguageNegotiator.Negotiate("pl;level=2;q=0.95, en;q=0.5", Supported, Supported[0]);

      await Assert.That(malformedQ.Canonical).IsEqualTo("en");
      await Assert.That(injected).IsFalse();
      await Assert.That(injectedUtf8).IsFalse();
      await Assert.That(extraParams.Canonical).IsEqualTo("pl");
   }

   [Test]
   public async Task ParsesRangesSortedDeterministically()
   {
      var ranges = AcceptLanguageNegotiator.ParseRanges("en;q=0.5, de-AT;q=0.9, fr;q=0.9, *;q=0.1");

      await Assert.That(ranges.Count).IsEqualTo(4);
      await Assert.That(ranges[0].Tag).IsEqualTo("de-AT");
      await Assert.That(ranges[0].QualityMilli).IsEqualTo((ushort)900);
      await Assert.That(ranges[1].Tag).IsEqualTo("fr");
      await Assert.That(ranges[2].Tag).IsEqualTo("en");
      await Assert.That(ranges[3].IsWildcard).IsTrue();
   }
}
