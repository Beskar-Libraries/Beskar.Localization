using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Tests;

public sealed class LocaleTagTests
{
   [Test]
   public async Task ParsesAndCanonicalizesBcp47Subtags()
   {
      var us = LocaleTag.Parse("en_us", CultureInfo.InvariantCulture);
      var zh = LocaleTag.Parse("ZH-hans-cn", CultureInfo.InvariantCulture);
      var latam = LocaleTag.Parse("ES_419", CultureInfo.InvariantCulture);

      await Assert.That(us.Canonical).IsEqualTo("en-US");
      await Assert.That(us.Normalized).IsEqualTo("en-us");
      await Assert.That(us.Language.ToString()).IsEqualTo("en");
      await Assert.That(us.Region.ToString()).IsEqualTo("US");
      await Assert.That(us.Script.IsEmpty).IsTrue();

      await Assert.That(zh.Canonical).IsEqualTo("zh-Hans-CN");
      await Assert.That(zh.Normalized).IsEqualTo("zh-hans-cn");
      await Assert.That(zh.Language.ToString()).IsEqualTo("zh");
      await Assert.That(zh.Script.ToString()).IsEqualTo("Hans");
      await Assert.That(zh.Region.ToString()).IsEqualTo("CN");

      await Assert.That(latam.Canonical).IsEqualTo("es-419");
      await Assert.That(latam.Region.ToString()).IsEqualTo("419");
   }

   [Test]
   public async Task DetectsRightToLeftLanguagesScriptOverridesAndPseudoLocales()
   {
      await Assert.That(LocaleTag.Parse("ar", CultureInfo.InvariantCulture).Direction).IsEqualTo(TextDirection.RightToLeft);
      await Assert.That(LocaleTag.Parse("ar-SA", CultureInfo.InvariantCulture).IsRightToLeft).IsTrue();
      await Assert.That(LocaleTag.Parse("ar-SA", CultureInfo.InvariantCulture).HtmlDirection).IsEqualTo("rtl");
      await Assert.That(LocaleTag.Parse("he-IL", CultureInfo.InvariantCulture).Direction).IsEqualTo(TextDirection.RightToLeft);
      await Assert.That(LocaleTag.Parse("fa", CultureInfo.InvariantCulture).Direction).IsEqualTo(TextDirection.RightToLeft);
      await Assert.That(LocaleTag.Parse("ur-PK", CultureInfo.InvariantCulture).Direction).IsEqualTo(TextDirection.RightToLeft);
      await Assert.That(LocaleTag.Parse("az-Arab", CultureInfo.InvariantCulture).Direction).IsEqualTo(TextDirection.RightToLeft);
      await Assert.That(LocaleTag.Parse("qps-plocm", CultureInfo.InvariantCulture).Direction).IsEqualTo(TextDirection.RightToLeft);

      await Assert.That(LocaleTag.Parse("ar-Latn", CultureInfo.InvariantCulture).Direction).IsEqualTo(TextDirection.LeftToRight);
      await Assert.That(LocaleTag.Parse("en-US", CultureInfo.InvariantCulture).Direction).IsEqualTo(TextDirection.LeftToRight);
      await Assert.That(LocaleTag.Parse("de-DE", CultureInfo.InvariantCulture).HtmlDirection).IsEqualTo("ltr");

      await Assert.That(LocaleTag.Parse("qps-ploc", CultureInfo.InvariantCulture).IsPseudoLocale).IsTrue();
      await Assert.That(LocaleTag.Parse("qps-plocm", CultureInfo.InvariantCulture).IsPseudoLocale).IsTrue();
      await Assert.That(LocaleTag.Parse("en-US", CultureInfo.InvariantCulture).IsPseudoLocale).IsFalse();
   }

   [Test]
   public async Task WalksParentChainAndStripsTrailingSingletonsDeterministically()
   {
      var leaf = LocaleTag.Parse("zh-Hans-CN", CultureInfo.InvariantCulture);
      var scriptParent = leaf.GetParent();
      var langParent = scriptParent.GetParent();
      var rootParent = langParent.GetParent();

      await Assert.That(leaf.HasParent).IsTrue();
      await Assert.That(scriptParent.Canonical).IsEqualTo("zh-Hans");
      await Assert.That(langParent.Canonical).IsEqualTo("zh");
      await Assert.That(langParent.HasParent).IsFalse();
      await Assert.That(rootParent.IsEmpty).IsTrue();

      var extTag = LocaleTag.Parse("en-u-ca-gregory", CultureInfo.InvariantCulture);
      var extParent1 = extTag.GetParent();
      var extParent2 = extParent1.GetParent();

      await Assert.That(extParent1.Canonical).IsEqualTo("en-u-ca");
      await Assert.That(extParent2.Canonical).IsEqualTo("en");
   }

   [Test]
   public async Task RejectsMalformedUnsafeAndDanglingSingletonBcp47Tags()
   {
      await Assert.That(LocaleTag.TryParse("", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("   ", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en-", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("-en", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en--US", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en\r\nX-Injected: 1", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("123", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en-verylongsubtag", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse(new string('a', 65), CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en-a-b-c-d-e-f-g-h-i", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en-u", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en-u-x-custom", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en-x", CultureInfo.InvariantCulture, out _)).IsFalse();
   }

   [Test]
   public async Task FormatsToCharAndUtf8SpansWithoutAllocation()
   {
      var tag = LocaleTag.Parse("de-AT", CultureInfo.InvariantCulture);
      var charBuf = new char[16];
      var utf8Buf = new byte[16];

      var charOk = tag.TryFormat(charBuf, out var charLen, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture);
      var lowerOk = tag.TryFormat(charBuf, out var lowerLen, "l", CultureInfo.InvariantCulture);
      var utf8Ok = tag.TryFormat(utf8Buf, out var utf8Len, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture);

      await Assert.That(charOk).IsTrue();
      await Assert.That(charLen).IsEqualTo(5);
      await Assert.That(lowerOk).IsTrue();
      await Assert.That(new string(charBuf, 0, lowerLen)).IsEqualTo("de-at");
      await Assert.That(utf8Ok).IsTrue();
      await Assert.That(Encoding.UTF8.GetString(utf8Buf, 0, utf8Len)).IsEqualTo("de-AT");
   }
}
