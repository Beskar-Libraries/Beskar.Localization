using System.Globalization;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;
using Beskar.Localization.Plurals;

namespace Beskar.Localization.Tests;

public sealed class LocaleTagAndPluralOperandsEdgeCaseTests
{
   [Test]
   public async Task RejectsControlCharsEvenAtBoundariesInLocaleTagAndNormalizer()
   {
      var normBuf = new char[LocaleTag.MaxLength];

      await Assert.That(LocaleTag.TryParse("en\r\n", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("\nen", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en\0", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en\v", CultureInfo.InvariantCulture, out _)).IsFalse();

      await Assert.That(LocaleTagNormalizer.TryNormalize("en\r\n".AsSpan(), normBuf, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalize("\ren".AsSpan(), normBuf, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalize("en\0".AsSpan(), normBuf, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalizeUtf8("en\r\n"u8, normBuf, out _)).IsFalse();
      await Assert.That(LocaleTagNormalizer.TryNormalize("  EN_us  ".AsSpan(), normBuf, out var len)).IsTrue();
      await Assert.That(new string(normBuf, 0, len)).IsEqualTo("en-us");
   }

   [Test]
   public async Task HandlesPrivateUseTagsHasParentConsistencyAndFormattingBoundaries()
   {
      var privateSingle = LocaleTag.Parse("x-a", CultureInfo.InvariantCulture);
      var privateMulti = LocaleTag.Parse("x-private-sub", CultureInfo.InvariantCulture);
      var langPrivateShort = LocaleTag.Parse("en-x-1-b", CultureInfo.InvariantCulture);
      var langPrivateNamed = LocaleTag.Parse("en-x-foo-bar", CultureInfo.InvariantCulture);

      await Assert.That(privateSingle.Canonical).IsEqualTo("x-a");
      await Assert.That(privateSingle.HasParent).IsFalse();
      await Assert.That(privateSingle.GetParent().IsEmpty).IsTrue();

      await Assert.That(privateMulti.HasParent).IsTrue();
      await Assert.That(privateMulti.GetParent().Canonical).IsEqualTo("x-private");
      await Assert.That(privateMulti.GetParent().HasParent).IsFalse();

      await Assert.That(langPrivateShort.Canonical).IsEqualTo("en-x-1-b");
      await Assert.That(langPrivateShort.GetParent().Canonical).IsEqualTo("en");
      await Assert.That(langPrivateNamed.GetParent().Canonical).IsEqualTo("en-x-foo");
      await Assert.That(langPrivateNamed.GetParent().GetParent().Canonical).IsEqualTo("en");

      await Assert.That(LocaleTag.TryParse("x", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en-x", CultureInfo.InvariantCulture, out _)).IsFalse();
      await Assert.That(LocaleTag.TryParse("en-u-x-custom", CultureInfo.InvariantCulture, out _)).IsFalse();

      var smallChar = new char[2];
      var smallByte = new byte[2];
      var deAt = LocaleTag.Parse("de-AT", CultureInfo.InvariantCulture);

      await Assert.That(deAt.TryFormat(smallChar, out _, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture)).IsFalse();
      await Assert.That(deAt.TryFormat(smallByte, out _, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture)).IsFalse();
      await Assert.That(deAt.ToString("lower", CultureInfo.InvariantCulture)).IsEqualTo("de-at");
      await Assert.That(deAt.CompareTo(LocaleTag.English)).IsLessThan(0);
      await Assert.That(LocaleTag.Empty.IsEmpty).IsTrue();
      await Assert.That(LocaleTag.Empty.HasParent).IsFalse();
      await Assert.That(LocaleTag.Empty.GetParent().IsEmpty).IsTrue();
   }

   [Test]
   public async Task HandlesSmallDoublesHighPrecisionFractionsCompactExponentsAndNonFiniteOperands()
   {
      var tinyDouble = PluralOperands.FromDouble(0.00001);
      await Assert.That(tinyDouble.IsInteger).IsFalse();
      await Assert.That(tinyDouble.IntegerDigits).IsEqualTo(0UL);
      await Assert.That(tinyDouble.VisibleFractionDigitCount).IsEqualTo(5);
      await Assert.That(tinyDouble.VisibleFractionDigits).IsEqualTo(1UL);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", tinyDouble)).IsEqualTo(PluralCategory.Other);

      var nanOp = PluralOperands.FromDouble(double.NaN);
      var infOp = PluralOperands.FromDouble(double.PositiveInfinity);
      await Assert.That(nanOp.AbsoluteValue).IsEqualTo(0.0);
      await Assert.That(infOp.AbsoluteValue).IsEqualTo(0.0);

      var parsedLongFrac = PluralOperands.TryParse("1.12345678901234567899", out var longFracOp);
      await Assert.That(parsedLongFrac).IsTrue();
      await Assert.That(longFracOp.VisibleFractionDigitCount).IsEqualTo(20);
      await Assert.That(longFracOp.AbsoluteValue).IsGreaterThan(1.12);
      await Assert.That(longFracOp.AbsoluteValue).IsLessThan(1.13);

      var parsedCompact = PluralOperands.TryParse("1c6", out var compactOp);
      await Assert.That(parsedCompact).IsTrue();
      await Assert.That(compactOp.IntegerDigits).IsEqualTo(1_000_000UL);
      await Assert.That(compactOp.CompactExponent).IsEqualTo(6);
      await Assert.That(CldrPluralRules.SelectCardinal("fr", compactOp)).IsEqualTo(PluralCategory.Many);

      var parsedFracCompact = PluralOperands.TryParse("1.5e2", out var fracCompactOp);
      await Assert.That(parsedFracCompact).IsTrue();
      await Assert.That(fracCompactOp.IntegerDigits).IsEqualTo(150UL);

      await Assert.That(PluralOperands.TryParse("", out _)).IsFalse();
      await Assert.That(PluralOperands.TryParse("+", out _)).IsFalse();
      await Assert.That(PluralOperands.TryParse("1.2.3", out _)).IsFalse();
      await Assert.That(PluralOperands.TryParse("1c-2", out _)).IsFalse();
      await Assert.That(PluralOperands.TryParse("1c19", out _)).IsFalse();
      await Assert.That(PluralOperands.TryParse("abc", out _)).IsFalse();

      var uintOp = PluralOperands.FromUInt64(42UL);
      await Assert.That(uintOp.IntegerDigits).IsEqualTo(42UL);
      await Assert.That(uintOp.IsInteger).IsTrue();
   }

   [Test]
   public async Task EvaluatesExtendedCldrCardinalAndOrdinalRulesAcrossAdditionalLanguages()
   {
      await Assert.That(CldrPluralRules.SelectCardinal("be", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("be", 2)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("be", 5)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("be", 1.5m)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("hr", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("hr", 2.1m)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("sr", 3)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("bs", 5)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("he", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("he", 2)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectCardinal("he", 0.5m)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("he", 5)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("lt", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("lt", 3)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("lt", 1.5m)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("lt", 15)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("lv", 0)).IsEqualTo(PluralCategory.Zero);
      await Assert.That(CldrPluralRules.SelectCardinal("lv", 11)).IsEqualTo(PluralCategory.Zero);
      await Assert.That(CldrPluralRules.SelectCardinal("lv", 21)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("lv", 2)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("ro", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("ro", 0)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("ro", 19)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("ro", 20)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("ga", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("ga", 2)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectCardinal("ga", 4)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("ga", 8)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("ga", 11)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("gd", 11)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("gd", 12)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectCardinal("gd", 15)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("gd", 20)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("mt", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("mt", 2)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectCardinal("mt", 0)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("mt", 15)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("mt", 25)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("is", 21)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("is", 11)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectCardinal("mk", 21)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("hi", 0)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("fil", 4)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectCardinal("fil", 5)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("es", 1_000_000)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("it", 1_000_000)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("pt-PT-x-foo", 0)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectOrdinal("fr", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("fr", 2)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectOrdinal("ca", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("ca", 2)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectOrdinal("ca", 4)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectOrdinal("hu", 5)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("uk", 23)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectOrdinal("uk", 13)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectOrdinal("ka", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("ka", 40)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectOrdinal("mk", 27)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectOrdinal("sq", 4)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectOrdinal("hi", 6)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectOrdinal("mr", 4)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectOrdinal("bn", 9)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("kk", 6)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectOrdinal("az", 100)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectOrdinal("az", 6)).IsEqualTo(PluralCategory.Many);

      await Assert.That(CldrPluralRules.MapGettextPluralIndex("ar", 3, 6)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.MapGettextPluralIndex("sl", 1, 4)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.MapGettextPluralIndex("hr", 1, 3)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.MapGettextPluralIndex("ga", 3, 5)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.MapGettextPluralIndex("ja", 0, 1)).IsEqualTo(PluralCategory.Other);
   }
}
