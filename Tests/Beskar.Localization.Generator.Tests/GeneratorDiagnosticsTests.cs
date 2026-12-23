using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorDiagnosticsTests
{
   [Test]
   public async Task ReportsBloc001WhenTypeOrEnclosingTypeIsNotPartialOrIsGeneric()
   {
      var nonPartial = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      public class BadCatalog { }
      """;

      var generic = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      public partial class BadGeneric<T> { }
      """;

      var nonPartialOuter = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      public class NonPartialOuter
      {
         [LocalizationCatalog]
         public partial class NestedCatalog { }
      }
      """;

      var r1 = GeneratorTestDriver.Run(nonPartial, new InMemoryAdditionalText("BadCatalog.en.json", """{"a":"b"}"""));
      var r2 = GeneratorTestDriver.Run(generic, new InMemoryAdditionalText("BadGeneric.en.json", """{"a":"b"}"""));
      var r3 = GeneratorTestDriver.Run(nonPartialOuter, new InMemoryAdditionalText("NestedCatalog.en.json", """{"a":"b"}"""));

      await Assert.That(r1.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
      await Assert.That(r2.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
      await Assert.That(r3.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc002Bloc003AndBloc004ForInvalidOrMissingCatalogFiles()
   {
      var invalidDefault = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog(DefaultLocale = "not_a_valid_bcp47_subtag_waytoolong")]
      public partial class Cat1;
      """;

      var danglingSingleton = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog(DefaultLocale = "en-u")]
      public partial class CatSingleton;
      """;

      var noFiles = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      public partial class Cat2;
      """;

      var missingDefault = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog(DefaultLocale = "en")]
      public partial class Cat3;
      """;

      var r1 = GeneratorTestDriver.Run(invalidDefault);
      var rSingleton = GeneratorTestDriver.Run(danglingSingleton);
      var r2 = GeneratorTestDriver.Run(noFiles);
      var r3 = GeneratorTestDriver.Run(missingDefault, new InMemoryAdditionalText("Cat3.de.json", """{"hello":"Hallo"}"""));

      await Assert.That(r1.RunResult.Diagnostics.Any(static d => d.Id == "BLOC002")).IsTrue();
      await Assert.That(rSingleton.RunResult.Diagnostics.Any(static d => d.Id == "BLOC002")).IsTrue();
      await Assert.That(r2.RunResult.Diagnostics.Any(static d => d.Id == "BLOC003")).IsTrue();
      await Assert.That(r3.RunResult.Diagnostics.Any(static d => d.Id == "BLOC004")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc005AndBloc006ForMalformedAndDuplicateJsonOrPoEntries()
   {
      var src = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      public partial class Cat;
      """;

      var malformedJson = GeneratorTestDriver.Run(src, new InMemoryAdditionalText("Cat.en.json", """{"a": 123}"""));
      var dupJson = GeneratorTestDriver.Run(src, new InMemoryAdditionalText("Cat.en.json", """{"a": "one", "a": "two"}"""));

      var dupPo = GeneratorTestDriver.Run(
         src,
         new InMemoryAdditionalText("Cat.en.po", "msgid \"k\"\nmsgstr \"v1\"\n\nmsgid \"k\"\nmsgstr \"v2\"\n"));

      await Assert.That(malformedJson.RunResult.Diagnostics.Any(static d => d.Id == "BLOC005")).IsTrue();
      await Assert.That(dupJson.RunResult.Diagnostics.Any(static d => d.Id == "BLOC006")).IsTrue();
      await Assert.That(dupPo.RunResult.Diagnostics.Any(static d => d.Id == "BLOC006")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc007MissingKeyAndBloc008ExtraKeyWithConfigurableSeverity()
   {
      var srcStrict = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      public partial class Cat;
      """;

      var srcWarning = """
      using Beskar.Localization.Contracts.Attributes;
      using Beskar.Localization.Contracts.Enums;
      namespace Demo;
      [LocalizationCatalog(MissingKeySeverity = LocalizationDiagnosticSeverity.Warning, ExtraKeySeverity = LocalizationDiagnosticSeverity.Error)]
      public partial class Cat;
      """;

      var en = new InMemoryAdditionalText("Cat.en.json", """{"a":"A","b":"B"}""");
      var de = new InMemoryAdditionalText("Cat.de.json", """{"a":"A-de","extra":"X"}""");

      var rStrict = GeneratorTestDriver.Run(srcStrict, en, de);
      var rWarn = GeneratorTestDriver.Run(srcWarning, en, de);

      await Assert.That(rStrict.RunResult.Diagnostics.Any(static d => d.Id == "BLOC007" && d.Severity == DiagnosticSeverity.Error)).IsTrue();
      await Assert.That(rStrict.RunResult.Diagnostics.Any(static d => d.Id == "BLOC008" && d.Severity == DiagnosticSeverity.Warning)).IsTrue();

      await Assert.That(rWarn.RunResult.Diagnostics.Any(static d => d.Id == "BLOC007" && d.Severity == DiagnosticSeverity.Warning)).IsTrue();
      await Assert.That(rWarn.RunResult.Diagnostics.Any(static d => d.Id == "BLOC008" && d.Severity == DiagnosticSeverity.Error)).IsTrue();
   }

   [Test]
   public async Task ReportsBloc009AndBloc010ForPlaceholderAndTypeMismatches()
   {
      var src = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      public partial class Cat;
      """;

      var mismatch = GeneratorTestDriver.Run(
         src,
         new InMemoryAdditionalText("Cat.en.json", """{"msg":"Hello {user}, {count:int}"}"""),
         new InMemoryAdditionalText("Cat.de.json", """{"msg":"Hallo {otherUser}"}"""));

      var typeMismatch = GeneratorTestDriver.Run(
         src,
         new InMemoryAdditionalText("Cat.en.json", """{"msg":"Count {count:int}"}"""),
         new InMemoryAdditionalText("Cat.de.json", """{"msg":"Count {count:DateTime}"}"""));

      await Assert.That(mismatch.RunResult.Diagnostics.Any(static d => d.Id == "BLOC009")).IsTrue();
      await Assert.That(typeMismatch.RunResult.Diagnostics.Any(static d => d.Id == "BLOC010")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc011Bloc012AndBloc013ForTemplateSyntaxPluralCategoriesAndFuzzyEntries()
   {
      var src = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      public partial class Cat;
      """;

      var badTemplate = GeneratorTestDriver.Run(
         src,
         new InMemoryAdditionalText("Cat.en.json", """{"broken":"{count, plural, one{# item}}"}"""));

      var missingPolishForms = GeneratorTestDriver.Run(
         src,
         new InMemoryAdditionalText("Cat.en.json", """{"items":"{count, plural, one{# item} other{# items}}"}"""),
         new InMemoryAdditionalText("Cat.pl.json", """{"items":"{count, plural, one{# rzecz} other{# rzeczy}}"}"""));

      var fuzzyPo = GeneratorTestDriver.Run(
         src,
         new InMemoryAdditionalText("Cat.en.po", "#, fuzzy\nmsgid \"hello\"\nmsgstr \"Hello\"\n"));

      await Assert.That(badTemplate.RunResult.Diagnostics.Any(static d => d.Id == "BLOC011")).IsTrue();
      await Assert.That(missingPolishForms.RunResult.Diagnostics.Any(static d => d.Id == "BLOC012")).IsTrue();
      await Assert.That(fuzzyPo.RunResult.Diagnostics.Any(static d => d.Id == "BLOC013")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc014ThroughBloc018ForCollisionsReservedMembersDuplicatesCyclesRequiredLocalesAndSelectMismatch()
   {
      var collisionSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      public partial class Cat;
      """;

      var idCollision = GeneratorTestDriver.Run(
         collisionSrc,
         new InMemoryAdditionalText("Cat.en.json", """{"user_name":"A","userName":"B"}"""));

      var groupCollision = GeneratorTestDriver.Run(
         collisionSrc,
         new InMemoryAdditionalText("Cat.en.json", """{"auth":"A","auth.login":"B"}"""));

      var reservedBoundCollision = GeneratorTestDriver.Run(
         collisionSrc,
         new InMemoryAdditionalText("Cat.en.json", """{"culture":"English"}"""));

      var dupLocale = GeneratorTestDriver.Run(
         collisionSrc,
         new InMemoryAdditionalText("dir1/Cat.en.json", """{"a":"1"}"""),
         new InMemoryAdditionalText("dir2/Cat.en.json", """{"a":"2"}"""));

      var cyclicFallback = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog]
      [LocalizationFallback("de-CH", "de-AT")]
      [LocalizationFallback("de-AT", "de-CH")]
      public partial class CyclicCat;
      """;

      var missingRequired = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog(RequiredLocales = ["en", "ja"])]
      public partial class ReqCat;
      """;

      var selectMismatch = GeneratorTestDriver.Run(
         collisionSrc,
         new InMemoryAdditionalText("Cat.en.json", """{"role":"{r, select, admin{Admin} mod{Mod} other{User}}"}"""),
         new InMemoryAdditionalText("Cat.de.json", """{"role":"{r, select, admin{Admin} other{Nutzer}}"}"""));

      var rCyclic = GeneratorTestDriver.Run(cyclicFallback, new InMemoryAdditionalText("CyclicCat.en.json", """{"a":"1"}"""));
      var rReq = GeneratorTestDriver.Run(missingRequired, new InMemoryAdditionalText("ReqCat.en.json", """{"a":"1"}"""));

      await Assert.That(idCollision.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
      await Assert.That(groupCollision.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
      await Assert.That(reservedBoundCollision.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
      await Assert.That(dupLocale.RunResult.Diagnostics.Any(static d => d.Id == "BLOC015")).IsTrue();
      await Assert.That(rCyclic.RunResult.Diagnostics.Any(static d => d.Id == "BLOC016")).IsTrue();
      await Assert.That(rReq.RunResult.Diagnostics.Any(static d => d.Id == "BLOC017")).IsTrue();
      await Assert.That(selectMismatch.RunResult.Diagnostics.Any(static d => d.Id == "BLOC018")).IsTrue();
   }
}
