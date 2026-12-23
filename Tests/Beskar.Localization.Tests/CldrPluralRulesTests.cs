using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Plurals;

namespace Beskar.Localization.Tests;

public sealed class CldrPluralRulesTests
{
   [Test]
   public async Task DistinguishesIntegerOneFromDecimalOnePointZeroInEnglish()
   {
      var intOne = CldrPluralRules.SelectCardinal("en", 1);
      var decOneZero = CldrPluralRules.SelectCardinal("en", 1.0m);
      var parsedOneZero = PluralOperands.TryParse("1.0", out var opOneZero);
      var parsedCat = CldrPluralRules.SelectCardinal("en", opOneZero);

      await Assert.That(intOne).IsEqualTo(PluralCategory.One);
      await Assert.That(decOneZero).IsEqualTo(PluralCategory.Other);
      await Assert.That(parsedOneZero).IsTrue();
      await Assert.That(opOneZero.VisibleFractionDigitCount).IsEqualTo(1);
      await Assert.That(parsedCat).IsEqualTo(PluralCategory.Other);
   }

   [Test]
   public async Task EvaluatesArabicSixPluralCategoriesAccurately()
   {
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 0)).IsEqualTo(PluralCategory.Zero);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 2)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 3)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 10)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 103)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 11)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 99)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 111)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 100)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 101)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectCardinal("ar", 1.5m)).IsEqualTo(PluralCategory.Other);
   }

   [Test]
   public async Task EvaluatesPolishAndRussianCardinalRulesAccurately()
   {
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 2)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 4)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 22)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 0)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 5)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 12)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 21)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("pl", 1.5m)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("ru", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("ru", 21)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("ru", 2)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("ru", 24)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("ru", 11)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("ru", 14)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("ru", 5)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("ru", 2.5m)).IsEqualTo(PluralCategory.Other);
   }

   [Test]
   public async Task EvaluatesFrenchCzechSlovenianWelshAndEastAsianRules()
   {
      await Assert.That(CldrPluralRules.SelectCardinal("fr", 0)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("fr", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("fr", 2)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectCardinal("fr", 1_000_000)).IsEqualTo(PluralCategory.Many);

      await Assert.That(CldrPluralRules.SelectCardinal("pt-PT", 0)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectCardinal("pt-BR", 0)).IsEqualTo(PluralCategory.One);

      await Assert.That(CldrPluralRules.SelectCardinal("cs", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("cs", 3)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("cs", 1.5m)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("cs", 5)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("sl", 101)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("sl", 102)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectCardinal("sl", 103)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("sl", 105)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("cy", 0)).IsEqualTo(PluralCategory.Zero);
      await Assert.That(CldrPluralRules.SelectCardinal("cy", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectCardinal("cy", 2)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectCardinal("cy", 3)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectCardinal("cy", 6)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectCardinal("cy", 4)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectCardinal("ja", 1)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectCardinal("zh-Hans", 1)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectCardinal("ko", 1)).IsEqualTo(PluralCategory.Other);
   }

   [Test]
   public async Task EvaluatesOrdinalRulesAcrossLanguages()
   {
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 2)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 3)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 4)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 11)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 12)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 13)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 21)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 22)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectOrdinal("en", 23)).IsEqualTo(PluralCategory.Few);

      await Assert.That(CldrPluralRules.SelectOrdinal("sv", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("sv", 2)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("sv", 11)).IsEqualTo(PluralCategory.Other);
      await Assert.That(CldrPluralRules.SelectOrdinal("sv", 22)).IsEqualTo(PluralCategory.One);

      await Assert.That(CldrPluralRules.SelectOrdinal("it", 8)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectOrdinal("it", 11)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectOrdinal("it", 12)).IsEqualTo(PluralCategory.Other);

      await Assert.That(CldrPluralRules.SelectOrdinal("cy", 0)).IsEqualTo(PluralCategory.Zero);
      await Assert.That(CldrPluralRules.SelectOrdinal("cy", 1)).IsEqualTo(PluralCategory.One);
      await Assert.That(CldrPluralRules.SelectOrdinal("cy", 2)).IsEqualTo(PluralCategory.Two);
      await Assert.That(CldrPluralRules.SelectOrdinal("cy", 3)).IsEqualTo(PluralCategory.Few);
      await Assert.That(CldrPluralRules.SelectOrdinal("cy", 5)).IsEqualTo(PluralCategory.Many);
      await Assert.That(CldrPluralRules.SelectOrdinal("cy", 10)).IsEqualTo(PluralCategory.Other);
   }

   [Test]
   public async Task HandlesExtremeIntegerOperandsWithoutOverflow()
   {
      var minInt = PluralOperands.FromInt32(int.MinValue);
      var minLong = PluralOperands.FromInt64(long.MinValue);

      await Assert.That(minInt.IntegerDigits).IsEqualTo(2147483648UL);
      await Assert.That(minLong.IntegerDigits).IsEqualTo(9223372036854775808UL);
      await Assert.That(CldrPluralRules.SelectCardinal("en", int.MinValue)).IsEqualTo(PluralCategory.Other);
   }
}
