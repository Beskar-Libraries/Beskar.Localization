using System.Globalization;
using Beskar.Localization.Contracts.Attributes;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Tests;

public sealed class ContractsModelsAndAttributesTests
{
   [Test]
   public async Task InitializesLocalizationCatalogAttributeWithExpectedDefaults()
   {
      var attr = new LocalizationCatalogAttribute();

      await Assert.That(attr.BaseName).IsNull();
      await Assert.That(attr.DefaultLocale).IsEqualTo("en");
      await Assert.That(attr.Format).IsEqualTo(CatalogSourceFormat.Auto);
      await Assert.That(attr.RequiredLocales).IsNull();
      await Assert.That(attr.EmitNestedGroups).IsTrue();
      await Assert.That(attr.EmitUtf8Methods).IsTrue();
      await Assert.That(attr.EmitDynamicLookup).IsTrue();
      await Assert.That(attr.EmitPseudoLocale).IsFalse();
      await Assert.That(attr.MissingKeySeverity).IsEqualTo(LocalizationDiagnosticSeverity.Error);
      await Assert.That(attr.ExtraKeySeverity).IsEqualTo(LocalizationDiagnosticSeverity.Warning);
      await Assert.That(attr.MissingPluralCategorySeverity).IsEqualTo(LocalizationDiagnosticSeverity.Warning);
      await Assert.That(attr.FuzzyOrEmptySeverity).IsEqualTo(LocalizationDiagnosticSeverity.Warning);
   }

   [Test]
   public async Task PreservesConfiguredLocalizationAttributesValues()
   {
      var catalogAttr = new LocalizationCatalogAttribute
      {
         BaseName = "Billing/Messages",
         DefaultLocale = "de-DE",
         Format = CatalogSourceFormat.Po,
         RequiredLocales = ["de-DE", "en-US"],
         EmitNestedGroups = false,
         EmitUtf8Methods = false,
         EmitDynamicLookup = false,
         EmitPseudoLocale = true,
         MissingKeySeverity = LocalizationDiagnosticSeverity.Hidden,
         ExtraKeySeverity = LocalizationDiagnosticSeverity.Error,
         MissingPluralCategorySeverity = LocalizationDiagnosticSeverity.Info,
         FuzzyOrEmptySeverity = LocalizationDiagnosticSeverity.Error
      };

      var aliasAttr = new LocalizationAliasAttribute("gsw", "de-CH");
      var fallbackAttr = new LocalizationFallbackAttribute("de-CH", "de");

      await Assert.That(catalogAttr.BaseName).IsEqualTo("Billing/Messages");
      await Assert.That(catalogAttr.DefaultLocale).IsEqualTo("de-DE");
      await Assert.That(catalogAttr.Format).IsEqualTo(CatalogSourceFormat.Po);
      await Assert.That(catalogAttr.RequiredLocales!.Length).IsEqualTo(2);
      await Assert.That(catalogAttr.EmitPseudoLocale).IsTrue();
      await Assert.That(aliasAttr.Alias).IsEqualTo("gsw");
      await Assert.That(aliasAttr.TargetLocale).IsEqualTo("de-CH");
      await Assert.That(fallbackAttr.Locale).IsEqualTo("de-CH");
      await Assert.That(fallbackAttr.FallbackLocale).IsEqualTo("de");
   }

   [Test]
   [Arguments(CatalogSourceFormat.Auto, (byte)0)]
   [Arguments(CatalogSourceFormat.Json, (byte)1)]
   [Arguments(CatalogSourceFormat.Po, (byte)2)]
   public async Task DefinesCatalogSourceFormatValues(CatalogSourceFormat value, byte expected)
   {
      await Assert.That((byte)value).IsEqualTo(expected);
      await Assert.That(Enum.IsDefined(value)).IsTrue();
   }

   [Test]
   [Arguments(LocaleFallbackStrategy.Bcp47SubtagAndDefault, (byte)0)]
   [Arguments(LocaleFallbackStrategy.ExactOrDefault, (byte)1)]
   [Arguments(LocaleFallbackStrategy.ParentOnly, (byte)2)]
   [Arguments(LocaleFallbackStrategy.Strict, (byte)3)]
   public async Task DefinesLocaleFallbackStrategyValues(LocaleFallbackStrategy value, byte expected)
   {
      await Assert.That((byte)value).IsEqualTo(expected);
      await Assert.That(Enum.IsDefined(value)).IsTrue();
   }

   [Test]
   [Arguments(LocalizationDiagnosticSeverity.Error, (byte)0)]
   [Arguments(LocalizationDiagnosticSeverity.Warning, (byte)1)]
   [Arguments(LocalizationDiagnosticSeverity.Info, (byte)2)]
   [Arguments(LocalizationDiagnosticSeverity.Hidden, (byte)3)]
   public async Task DefinesLocalizationDiagnosticSeverityValues(LocalizationDiagnosticSeverity value, byte expected)
   {
      await Assert.That((byte)value).IsEqualTo(expected);
      await Assert.That(Enum.IsDefined(value)).IsTrue();
   }

   [Test]
   [Arguments(MissingKeyBehavior.FallbackToDefault, (byte)0)]
   [Arguments(MissingKeyBehavior.ReturnKey, (byte)1)]
   [Arguments(MissingKeyBehavior.ReturnBracketedKey, (byte)2)]
   [Arguments(MissingKeyBehavior.Throw, (byte)3)]
   public async Task DefinesMissingKeyBehaviorValues(MissingKeyBehavior value, byte expected)
   {
      await Assert.That((byte)value).IsEqualTo(expected);
      await Assert.That(Enum.IsDefined(value)).IsTrue();
   }

   [Test]
   [Arguments(PluralCategory.Zero, (byte)0)]
   [Arguments(PluralCategory.One, (byte)1)]
   [Arguments(PluralCategory.Two, (byte)2)]
   [Arguments(PluralCategory.Few, (byte)3)]
   [Arguments(PluralCategory.Many, (byte)4)]
   [Arguments(PluralCategory.Other, (byte)5)]
   public async Task DefinesPluralCategoryValues(PluralCategory value, byte expected)
   {
      await Assert.That((byte)value).IsEqualTo(expected);
      await Assert.That(Enum.IsDefined(value)).IsTrue();
   }

   [Test]
   [Arguments(TextEscapeMode.None, (byte)0)]
   [Arguments(TextEscapeMode.Html, (byte)1)]
   [Arguments(TextEscapeMode.HtmlAttribute, (byte)2)]
   [Arguments(TextEscapeMode.JsonString, (byte)3)]
   [Arguments(TextEscapeMode.UrlComponent, (byte)4)]
   public async Task DefinesTextEscapeModeValues(TextEscapeMode value, byte expected)
   {
      await Assert.That((byte)value).IsEqualTo(expected);
      await Assert.That(Enum.IsDefined(value)).IsTrue();
   }

   [Test]
   [Arguments(TextDirection.LeftToRight, (byte)0)]
   [Arguments(TextDirection.RightToLeft, (byte)1)]
   [Arguments(TextDirection.Auto, (byte)2)]
   public async Task DefinesTextDirectionValues(TextDirection value, byte expected)
   {
      await Assert.That((byte)value).IsEqualTo(expected);
      await Assert.That(Enum.IsDefined(value)).IsTrue();
   }

   [Test]
   [Arguments(PluralRuleKind.Cardinal, (byte)0)]
   [Arguments(PluralRuleKind.Ordinal, (byte)1)]
   public async Task DefinesPluralRuleKindValues(PluralRuleKind value, byte expected)
   {
      await Assert.That((byte)value).IsEqualTo(expected);
      await Assert.That(Enum.IsDefined(value)).IsTrue();
   }

   [Test]
   public async Task DefinesAllNineteenPlaceholderTypeKinds()
   {
      var values = Enum.GetValues<PlaceholderTypeKind>();

      await Assert.That(values.Length).IsEqualTo(19);
      await Assert.That((byte)values[0]).IsEqualTo((byte)0);
      await Assert.That((byte)values[^1]).IsEqualTo((byte)18);
   }

   [Test]
   public async Task EvaluatesLocalizationKeyEqualityConversionsAndEmptySemantics()
   {
      var defaultKey = default(LocalizationKey);
      var emptyKey = new LocalizationKey(string.Empty);
      var nullKey = new LocalizationKey(null!);
      var authKey = new LocalizationKey("auth.login");
      var authKeySame = new LocalizationKey("auth.login");
      var authKeyUpper = new LocalizationKey("Auth.Login");

      string asString = authKey;
      ReadOnlySpan<char> asSpan = authKey;
      var spanText = asSpan.ToString();

      await Assert.That(defaultKey.IsEmpty).IsTrue();
      await Assert.That(defaultKey.Value).IsEqualTo(string.Empty);
      await Assert.That(defaultKey == emptyKey).IsTrue();
      await Assert.That(defaultKey == nullKey).IsTrue();
      await Assert.That(defaultKey.GetHashCode()).IsEqualTo(emptyKey.GetHashCode());

      await Assert.That(authKey.IsEmpty).IsFalse();
      await Assert.That(authKey == authKeySame).IsTrue();
      await Assert.That(authKey != authKeyUpper).IsTrue();
      await Assert.That(authKey.Equals((object)authKeySame)).IsTrue();
      await Assert.That(authKey.Equals((object)"auth.login")).IsFalse();
      await Assert.That(authKey.Equals((object?)null)).IsFalse();
      await Assert.That(authKey.GetHashCode()).IsEqualTo(authKeySame.GetHashCode());
      await Assert.That(authKey.ToString()).IsEqualTo("auth.login");
      await Assert.That(asString).IsEqualTo("auth.login");
      await Assert.That(spanText).IsEqualTo("auth.login");
   }

   [Test]
   public async Task CreatesLocalizedMessageViaFactoriesAndReportsArguments()
   {
      var simple = LocalizedMessage.FromKey("orders.created", "Order created");
      var noArgs = LocalizedMessage.Create("orders.empty");
      var withArgs = LocalizedMessage.Create("orders.summary", LocalizationArgument.Int32("count", 3));

      await Assert.That(simple.Key.Value).IsEqualTo("orders.created");
      await Assert.That(simple.DefaultText).IsEqualTo("Order created");
      await Assert.That(simple.HasArguments).IsFalse();

      await Assert.That(noArgs.Key.Value).IsEqualTo("orders.empty");
      await Assert.That(noArgs.DefaultText).IsNull();
      await Assert.That(noArgs.HasArguments).IsFalse();

      await Assert.That(withArgs.Key.Value).IsEqualTo("orders.summary");
      await Assert.That(withArgs.DefaultText).IsNull();
      await Assert.That(withArgs.HasArguments).IsTrue();
      await Assert.That(withArgs.Arguments!.Length).IsEqualTo(1);
   }

   [Test]
   [Arguments((ushort)0, 0.0, true)]
   [Arguments((ushort)1, 0.001, false)]
   [Arguments((ushort)500, 0.5, false)]
   [Arguments((ushort)999, 0.999, false)]
   [Arguments((ushort)1000, 1.0, false)]
   public async Task ComputesAcceptedLanguageRangeQualityAndExclusion(ushort qualityMilli, double expectedQuality, bool expectedExcluded)
   {
      var range = new AcceptedLanguageRange("de-AT", qualityMilli, 2, false);

      await Assert.That(range.Quality).IsEqualTo(expectedQuality);
      await Assert.That(range.IsExcluded).IsEqualTo(expectedExcluded);
      await Assert.That(range.OriginalIndex).IsEqualTo(2);
      await Assert.That(range.IsWildcard).IsFalse();
   }

   [Test]
   public async Task ComputesLocaleDescriptorCoveragePercentAndReportCompleteness()
   {
      var emptyDesc = new LocaleDescriptor(LocaleTag.English, TextDirection.LeftToRight, true, 0, 0, [LocaleTag.English]);
      var halfDesc = new LocaleDescriptor(LocaleTag.Parse("de", CultureInfo.InvariantCulture), TextDirection.LeftToRight, false, 4, 2, [LocaleTag.English]);
      var fullDesc = new LocaleDescriptor(LocaleTag.English, TextDirection.LeftToRight, true, 4, 4, [LocaleTag.English]);

      var completeReport = new CatalogCoverageReport(
         "Demo",
         LocaleTag.English,
         4,
         [fullDesc],
         new Dictionary<LocaleTag, IReadOnlyList<string>>());

      var incompleteReport = new CatalogCoverageReport(
         "Demo",
         LocaleTag.English,
         4,
         [fullDesc, halfDesc],
         new Dictionary<LocaleTag, IReadOnlyList<string>>
         {
            [halfDesc.Tag] = ["k3", "k4"]
         });

      var placeholder = new PlaceholderDescriptor("count", PlaceholderTypeKind.Int32, "N0");
      var keyDesc = new CatalogKeyDescriptor("orders.count", "OrdersCount", "Orders", [placeholder], true, false, "Order count");

      await Assert.That(emptyDesc.CoveragePercent).IsEqualTo(100.0);
      await Assert.That(halfDesc.CoveragePercent).IsEqualTo(50.0);
      await Assert.That(fullDesc.CoveragePercent).IsEqualTo(100.0);
      await Assert.That(completeReport.IsComplete).IsTrue();
      await Assert.That(incompleteReport.IsComplete).IsFalse();
      await Assert.That(keyDesc.Description).IsEqualTo("Order count");
      await Assert.That(keyDesc.HasPlural).IsTrue();
      await Assert.That(keyDesc.HasSelect).IsFalse();
   }

   [Test]
   [Arguments(int.MinValue)]
   [Arguments(-1)]
   [Arguments(0)]
   [Arguments(63)]
   public async Task RejectsMaxOutputLengthBelowMinimumBound(int invalidLength)
   {
      var options = new LocalizationFormattingOptions();

      await Assert.That(() => options.MaxOutputLength = invalidLength).Throws<ArgumentOutOfRangeException>();
   }

   [Test]
   [Arguments(64)]
   [Arguments(256)]
   [Arguments(65_536)]
   [Arguments(int.MaxValue)]
   public async Task AcceptsValidMaxOutputLengthValues(int validLength)
   {
      var options = new LocalizationFormattingOptions { MaxOutputLength = validLength };

      await Assert.That(options.MaxOutputLength).IsEqualTo(validLength);
   }

   [Test]
   public async Task VerifiesLocalizationFormattingOptionsDefaults()
   {
      var options = new LocalizationFormattingOptions();

      await Assert.That(options.FallbackStrategy).IsEqualTo(LocaleFallbackStrategy.Bcp47SubtagAndDefault);
      await Assert.That(options.MissingKeyBehavior).IsEqualTo(MissingKeyBehavior.FallbackToDefault);
      await Assert.That(options.EscapeMode).IsEqualTo(TextEscapeMode.None);
      await Assert.That(options.EnablePseudoLocalization).IsFalse();
      await Assert.That(options.MaxOutputLength).IsEqualTo(65_536);
   }

   [Test]
   public async Task HandlesAllTypedLocalizationArgumentFactoriesAndDefaultValue()
   {
      var defaultArg = default(LocalizationArgument);
      var nullStr = LocalizationArgument.String("s", null);
      var str = LocalizationArgument.String("s", "hello");
      var i32 = LocalizationArgument.Int32("i", -42);
      var i64 = LocalizationArgument.Int64("l", long.MaxValue);
      var dbl = LocalizationArgument.Double("d", 3.25);
      var dec = LocalizationArgument.Decimal("m", 12.50m);
      var utcDt = LocalizationArgument.DateTime("dt1", DateTime.MinValue);
      var maxDt = LocalizationArgument.DateTime("dt2", DateTime.MaxValue);
      var unspecDt = LocalizationArgument.DateTime("dt3", new DateTime(2026, 6, 15, 8, 0, 0, DateTimeKind.Unspecified));
      var dto = LocalizationArgument.DateTimeOffset("dto", new DateTimeOffset(2026, 6, 15, 8, 0, 0, TimeSpan.FromHours(2)));
      var dOnly = LocalizationArgument.DateOnly("do", new DateOnly(2026, 6, 15));
      var tOnly = LocalizationArgument.TimeOnly("to", new TimeOnly(9, 15, 30));
      var guid = LocalizationArgument.Guid("g", Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", CultureInfo.InvariantCulture));
      var bTrue = LocalizationArgument.Boolean("bt", true);
      var bFalse = LocalizationArgument.Boolean("bf", false);

      await Assert.That(defaultArg.Name).IsEqualTo(string.Empty);
      await Assert.That(defaultArg.Kind).IsEqualTo(PlaceholderTypeKind.String);
      await Assert.That(defaultArg.StringValue).IsNull();
      await Assert.That(defaultArg.TryGetPluralOperands(out _)).IsFalse();
      await Assert.That(defaultArg.TryGetDouble(out _)).IsFalse();

      await Assert.That(nullStr.StringValue).IsEqualTo(string.Empty);
      await Assert.That(str.StringValue).IsEqualTo("hello");
      await Assert.That(i32.Int64Value).IsEqualTo(-42L);
      await Assert.That(i32.DoubleValue).IsEqualTo(-42.0);
      await Assert.That(i32.DecimalValue).IsEqualTo(-42m);
      await Assert.That(i64.Int64Value).IsEqualTo(long.MaxValue);
      await Assert.That(dbl.DoubleValue).IsEqualTo(3.25);
      await Assert.That(dec.DecimalValue).IsEqualTo(12.50m);
      await Assert.That(utcDt.DateTimeOffsetValue.Year).IsEqualTo(1);
      await Assert.That(maxDt.DateTimeOffsetValue.Year).IsEqualTo(9999);
      await Assert.That(unspecDt.DateTimeOffsetValue.Offset).IsEqualTo(TimeSpan.Zero);
      await Assert.That(dto.DateTimeOffsetValue.Offset).IsEqualTo(TimeSpan.FromHours(2));
      await Assert.That(dOnly.DateOnlyValue).IsEqualTo(new DateOnly(2026, 6, 15));
      await Assert.That(tOnly.TimeOnlyValue).IsEqualTo(new TimeOnly(9, 15, 30));
      await Assert.That(guid.GuidValue).IsEqualTo(Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", CultureInfo.InvariantCulture));
      await Assert.That(bTrue.BooleanValue).IsTrue();
      await Assert.That(bFalse.BooleanValue).IsFalse();
   }

   [Test]
   public async Task EvaluatesLocalizationArgumentTryGetPluralOperandsAndTryGetDoubleAcrossAllKinds()
   {
      var strNum = LocalizationArgument.String("n", "12.50");
      var strBad = LocalizationArgument.String("n", "abc");
      var i32 = LocalizationArgument.Int32("i", 7);
      var i64 = LocalizationArgument.Int64("l", -9_000_000_000L);
      var dbl = LocalizationArgument.Double("d", 2.5);
      var dec = LocalizationArgument.Decimal("m", 1.00m);
      var guid = LocalizationArgument.Guid("g", Guid.Empty);
      var flag = LocalizationArgument.Boolean("b", true);
      var date = LocalizationArgument.DateOnly("do", new DateOnly(2026, 1, 1));
      var time = LocalizationArgument.TimeOnly("to", new TimeOnly(12, 0));
      var dto = LocalizationArgument.DateTimeOffset("dto", DateTimeOffset.UnixEpoch);

      await Assert.That(strNum.TryGetPluralOperands(out var opStr)).IsTrue();
      await Assert.That(opStr.VisibleFractionDigitCount).IsEqualTo(2);
      await Assert.That(strNum.TryGetDouble(out var dblStr)).IsTrue();
      await Assert.That(dblStr).IsEqualTo(12.5);

      await Assert.That(strBad.TryGetPluralOperands(out _)).IsFalse();
      await Assert.That(strBad.TryGetDouble(out _)).IsFalse();

      await Assert.That(i32.TryGetPluralOperands(out var opI32)).IsTrue();
      await Assert.That(opI32.IntegerDigits).IsEqualTo(7UL);
      await Assert.That(i32.TryGetDouble(out var dblI32)).IsTrue();
      await Assert.That(dblI32).IsEqualTo(7.0);

      await Assert.That(i64.TryGetPluralOperands(out var opI64)).IsTrue();
      await Assert.That(opI64.IntegerDigits).IsEqualTo(9_000_000_000UL);
      await Assert.That(i64.TryGetDouble(out var dblI64)).IsTrue();
      await Assert.That(dblI64).IsEqualTo(-9_000_000_000.0);

      await Assert.That(dbl.TryGetPluralOperands(out var opDbl)).IsTrue();
      await Assert.That(opDbl.VisibleFractionDigits).IsEqualTo(5UL);
      await Assert.That(dbl.TryGetDouble(out var dblDbl)).IsTrue();
      await Assert.That(dblDbl).IsEqualTo(2.5);

      await Assert.That(dec.TryGetPluralOperands(out var opDec)).IsTrue();
      await Assert.That(opDec.VisibleFractionDigitCount).IsEqualTo(2);
      await Assert.That(dec.TryGetDouble(out var dblDec)).IsTrue();
      await Assert.That(dblDec).IsEqualTo(1.0);

      await Assert.That(guid.TryGetPluralOperands(out _)).IsFalse();
      await Assert.That(guid.TryGetDouble(out _)).IsFalse();
      await Assert.That(flag.TryGetPluralOperands(out _)).IsFalse();
      await Assert.That(flag.TryGetDouble(out _)).IsFalse();
      await Assert.That(date.TryGetPluralOperands(out _)).IsFalse();
      await Assert.That(date.TryGetDouble(out _)).IsFalse();
      await Assert.That(time.TryGetPluralOperands(out _)).IsFalse();
      await Assert.That(time.TryGetDouble(out _)).IsFalse();
      await Assert.That(dto.TryGetPluralOperands(out _)).IsFalse();
      await Assert.That(dto.TryGetDouble(out _)).IsFalse();
   }

   [Test]
   public async Task ConvertsBoxedPrimitivesAndCustomObjectsViaFromObject()
   {
      var s = LocalizationArgument.FromObject("s", (short)12);
      var b = LocalizationArgument.FromObject("b", (byte)255);
      var u32 = LocalizationArgument.FromObject("u", 42u);
      var u64 = LocalizationArgument.FromObject("ul", 99UL);
      var ch = LocalizationArgument.FromObject("c", 'Z');
      var flt = LocalizationArgument.FromObject("f", 2.25f);
      var obj = LocalizationArgument.FromObject("o", TimeSpan.FromMinutes(5));

      await Assert.That(s.Kind).IsEqualTo(PlaceholderTypeKind.String);
      await Assert.That(s.StringValue).IsEqualTo("12");
      await Assert.That(b.StringValue).IsEqualTo("255");
      await Assert.That(u32.StringValue).IsEqualTo("42");
      await Assert.That(u64.StringValue).IsEqualTo("99");
      await Assert.That(ch.StringValue).IsEqualTo("Z");
      await Assert.That(flt.Kind).IsEqualTo(PlaceholderTypeKind.Double);
      await Assert.That(flt.DoubleValue).IsEqualTo(2.25);
      await Assert.That(obj.StringValue).IsEqualTo("00:05:00");
      await Assert.That(obj.ObjectValue).IsEqualTo(TimeSpan.FromMinutes(5));
   }
}
