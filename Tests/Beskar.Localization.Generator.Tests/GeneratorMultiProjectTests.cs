using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorMultiProjectTests
{
   [Test]
   public async Task CompilesAndExecutesCatalogsAcrossReferencedAssembliesWithInternalsVisibleTo()
   {
      var sharedSource = """
      using System.Runtime.CompilerServices;
      using Beskar.Localization.Contracts.Attributes;

      [assembly: InternalsVisibleTo("HostAppProject")]

      namespace SharedDomain;

      [LocalizationCatalog(BaseName = "SharedMessages", DefaultLocale = "en")]
      public partial class SharedMessages;

      [LocalizationCatalog(BaseName = "InternalMessages", DefaultLocale = "en")]
      internal partial class InternalDomainMessages;
      """;

      AdditionalText[] sharedFiles =
      [
         new InMemoryAdditionalText("Locales/SharedMessages.en.json", """{"common":{"ok":"OK","greet":"Hello {user}"}}"""),
         new InMemoryAdditionalText("Locales/SharedMessages.de.json", """{"common":{"ok":"In Ordnung","greet":"Hallo {user}"}}"""),
         new InMemoryAdditionalText("Locales/InternalMessages.en.json", """{"secret":{"ready":"Domain ready"}}"""),
         new InMemoryAdditionalText("Locales/InternalMessages.de.json", """{"secret":{"ready":"Domäne bereit"}}""")
      ];

      var projectA = GeneratorTestDriver.CompileAndEmit("SharedDomainProject", sharedSource, sharedFiles);
      var projectAErrors = projectA.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(projectAErrors).IsEmpty();
      await Assert.That(projectA.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(2);

      var hostSource = """
      using Beskar.Localization.Contracts.Attributes;
      using Beskar.Localization.Contracts.Models;
      using Beskar.Localization.Runtime;
      using SharedDomain;

      namespace HostApp;

      [LocalizationCatalog(BaseName = "HostMessages", DefaultLocale = "en")]
      public partial class HostMessages;

      public static class MultiProjectProbe
      {
         public static string EvaluateAll()
         {
            var shared = SharedMessages.For("de").Common.Greet("Ada");
            var internalMsg = InternalDomainMessages.For("de").Secret.Ready();
            var host = HostMessages.For("de").Home.Title();
            var registry = new CompositeLocalizationCatalogRegistry([SharedMessages.Instance, InternalDomainMessages.Instance, HostMessages.Instance]);
            var formatter = new DefaultLocalizationFormatter(registry);
            var combined = formatter.Format("de", SharedMessages.Keys.CommonOk);
            return $"{shared}|{internalMsg}|{host}|{combined}|{registry.Catalogs.Count}";
         }
      }
      """;

      AdditionalText[] hostFiles =
      [
         new InMemoryAdditionalText("Locales/HostMessages.en.json", """{"home":{"title":"Dashboard"}}"""),
         new InMemoryAdditionalText("Locales/HostMessages.de.json", """{"home":{"title":"Übersicht"}}""")
      ];

      var projectB = GeneratorTestDriver.CompileAndEmit(
         "HostAppProject",
         hostSource,
         hostFiles,
         additionalReferences: [projectA.Reference]);

      var projectBErrors = projectB.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(projectBErrors).IsEmpty();
      await Assert.That(projectB.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(1);
      await Assert.That(projectB.RunResult.Results[0].GeneratedSources[0].HintName).IsEqualTo("HostApp.HostMessages.Localization.g.cs");

      var loadContext = GeneratorTestDriver.CreateIsolatedLoadContext(projectA.AssemblyBytes, projectB.AssemblyBytes);

      try
      {
         var hostAssembly = loadContext.Assemblies.Single(static a => a.GetName().Name == "HostAppProject");
         var probeType = hostAssembly.GetType("HostApp.MultiProjectProbe")!;
         var result = (string)probeType.GetMethod("EvaluateAll")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("Hallo Ada|Domäne bereit|Übersicht|In Ordnung|3");
      }
      finally
      {
         loadContext.Unload();
      }
   }

   [Test]
   public async Task CompilesThreeTierProjectGraphWithSameClassNameInDistinctNamespaces()
   {
      var coreSource = """
      using Beskar.Localization.Contracts.Attributes;
      namespace TierCore;
      [LocalizationCatalog(BaseName = "CoreStrings", DefaultLocale = "en")]
      public partial class Messages;
      """;

      var billingSource = """
      using Beskar.Localization.Contracts.Attributes;
      namespace TierBilling;
      [LocalizationCatalog(BaseName = "BillingStrings", DefaultLocale = "en")]
      public partial class Messages;
      """;

      var webSource = """
      using Beskar.Localization.Contracts.Attributes;
      using Beskar.Localization.Runtime;
      namespace TierWeb;

      [LocalizationCatalog(BaseName = "WebStrings", DefaultLocale = "en")]
      public partial class Messages;

      public static class TierProbe
      {
         public static string Run()
         {
            var registry = new CompositeLocalizationCatalogRegistry(
            [
               TierCore.Messages.Instance,
               TierBilling.Messages.Instance,
               TierWeb.Messages.Instance
            ]);
            var formatter = new DefaultLocalizationFormatter(registry);
            return $"{formatter.Format("en", "core.k")}|{formatter.Format("en", "billing.k")}|{formatter.Format("en", "web.k")}|{registry.Catalogs.Count}";
         }
      }
      """;

      var tier1 = GeneratorTestDriver.CompileAndEmit(
         "TierCoreProject",
         coreSource,
         [new InMemoryAdditionalText("CoreStrings.en.json", """{"core":{"k":"CoreVal"}}""")]);

      var tier2 = GeneratorTestDriver.CompileAndEmit(
         "TierBillingProject",
         billingSource,
         [new InMemoryAdditionalText("BillingStrings.en.json", """{"billing":{"k":"BillVal"}}""")],
         additionalReferences: [tier1.Reference]);

      var tier3 = GeneratorTestDriver.CompileAndEmit(
         "TierWebProject",
         webSource,
         [new InMemoryAdditionalText("WebStrings.en.json", """{"web":{"k":"WebVal"}}""")],
         additionalReferences: [tier1.Reference, tier2.Reference]);

      await Assert.That(tier1.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
      await Assert.That(tier2.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
      await Assert.That(tier3.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();

      var loadContext = GeneratorTestDriver.CreateIsolatedLoadContext(tier1.AssemblyBytes, tier2.AssemblyBytes, tier3.AssemblyBytes);

      try
      {
         var webAsm = loadContext.Assemblies.Single(static a => a.GetName().Name == "TierWebProject");
         var result = (string)webAsm.GetType("TierWeb.TierProbe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("CoreVal|BillVal|WebVal|3");
      }
      finally
      {
         loadContext.Unload();
      }
   }

   [Test]
   public async Task IsolatesPathQualifiedBaseNamesAcrossMultipleModuleDirectoriesInOneProject()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      using Beskar.Localization.Runtime;

      namespace ModularHost;

      [LocalizationCatalog(BaseName = "Billing/Messages", DefaultLocale = "en")]
      public partial class BillingMessages;

      [LocalizationCatalog(BaseName = "Shipping/Messages", DefaultLocale = "en")]
      public partial class ShippingMessages;

      public static class ModuleProbe
      {
         public static string Run()
         {
            var registry = new CompositeLocalizationCatalogRegistry([BillingMessages.Instance, ShippingMessages.Instance]);
            var hasBilling = registry.TryGetCatalog("Billing/Messages", out _);
            var hasShipping = registry.TryGetCatalog("Shipping/Messages", out _);
            return $"{BillingMessages.For("de").Invoice()}|{ShippingMessages.For("de").Parcel()}|{hasBilling}|{hasShipping}";
         }
      }
      """;

      AdditionalText[] files =
      [
         new InMemoryAdditionalText("Modules/Billing/Messages.en.json", """{"invoice":"Invoice"}"""),
         new InMemoryAdditionalText("Modules/Billing/Messages.de.json", """{"invoice":"Rechnung"}"""),
         new InMemoryAdditionalText("Modules/Shipping/Messages.en.json", """{"parcel":"Parcel"}"""),
         new InMemoryAdditionalText("Modules/Shipping/Messages.de.json", """{"parcel":"Paket"}""")
      ];

      var compiled = GeneratorTestDriver.CompileAndEmit("ModularHostProject", source, files);
      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();
      await Assert.That(compiled.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(2);

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("ModularHost.ModuleProbe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("Rechnung|Paket|True|True");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task SupportsFolderBasedLocaleFirstAndGettextLcMessagesLayoutsWithoutFalseParentMatch()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;

      namespace LayoutDemo;

      [LocalizationCatalog(BaseName = "Auth", DefaultLocale = "en")]
      public partial class AuthCatalog;

      [LocalizationCatalog(BaseName = "Billing", DefaultLocale = "en")]
      public partial class BillingCatalog;

      [LocalizationCatalog(BaseName = "Gamma", DefaultLocale = "en")]
      public partial class GammaCatalog;

      [LocalizationCatalog(BaseName = "ui", DefaultLocale = "en")]
      public partial class UiCatalog;

      [LocalizationCatalog(BaseName = "Delta", DefaultLocale = "en")]
      public partial class DeltaPoCatalog;

      public static class LayoutProbe
      {
         public static string Run()
            => string.Join("|",
            [
               AuthCatalog.For("de").Login(),
               BillingCatalog.For("de").Pay(),
               GammaCatalog.For("de").Title(),
               UiCatalog.For("de").Ok(),
               DeltaPoCatalog.For("pl").Items(3),
               DeltaPoCatalog.For("pl").Items(5)
            ]);
      }
      """;

      AdditionalText[] files =
      [
         new InMemoryAdditionalText("Locales/Auth/en.json", """{"login":"Sign in"}"""),
         new InMemoryAdditionalText("Locales/Auth/de.json", """{"login":"Anmelden"}"""),
         new InMemoryAdditionalText("Locales/Auth/Billing.en.json", """{"pay":"Pay"}"""),
         new InMemoryAdditionalText("Locales/Auth/Billing.de.json", """{"pay":"Bezahlen"}"""),
         new InMemoryAdditionalText("Locales/en/Gamma.json", """{"title":"Hello"}"""),
         new InMemoryAdditionalText("Locales/de/Gamma.json", """{"title":"Hallo"}"""),
         new InMemoryAdditionalText("Locales/en/ui.json", """{"ok":"OK"}"""),
         new InMemoryAdditionalText("Locales/de/ui.json", """{"ok":"Gut"}"""),
         new InMemoryAdditionalText("Locales/en/LC_MESSAGES/Delta.po", "msgid \"items\"\nmsgid_plural \"items_p\"\nmsgstr[0] \"# item\"\nmsgstr[1] \"# items\"\n"),
         new InMemoryAdditionalText("Locales/pl/LC_MESSAGES/Delta.po", "msgid \"items\"\nmsgid_plural \"items_p\"\nmsgstr[0] \"# rzecz\"\nmsgstr[1] \"# rzeczy\"\nmsgstr[2] \"# rzeczy_many\"\nmsgstr[3] \"# rzeczy_other\"\n")
      ];

      var compiled = GeneratorTestDriver.CompileAndEmit("LayoutDemoProject", source, files);
      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();
      await Assert.That(compiled.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(5);

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("LayoutDemo.LayoutProbe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("Anmelden|Bezahlen|Hallo|Gut|3 rzeczy|5 rzeczy_many");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task SupportsSplitPartialDeclarationsReadonlyStructAndRecordContainers()
   {
      var primarySource = """
      using Beskar.Localization.Contracts.Attributes;

      namespace ContainersDemo;

      [LocalizationCatalog(BaseName = "SplitCat", DefaultLocale = "en")]
      public partial class SplitCatalog;

      [LocalizationCatalog(BaseName = "SplitCat", DefaultLocale = "en")]
      public readonly partial struct ReadonlyStructCatalog;

      public partial record OuterRecord
      {
         [LocalizationCatalog(BaseName = "SplitCat", DefaultLocale = "en")]
         public partial class InsideRecordCatalog;
      }

      public partial record struct OuterRecordStruct
      {
         [LocalizationCatalog(BaseName = "SplitCat", DefaultLocale = "en")]
         public readonly partial struct InsideRecordStructCatalog;
      }

      public static class ContainerProbe
      {
         public static string Run()
            => $"{SplitCatalog.For("de-CH").Ping()}|{ReadonlyStructCatalog.For("de").Ping()}|{OuterRecord.InsideRecordCatalog.For("de").Ping()}|{OuterRecordStruct.InsideRecordStructCatalog.For("en").Ping()}";
      }
      """;

      var secondarySource = """
      using Beskar.Localization.Contracts.Attributes;

      namespace ContainersDemo;

      [LocalizationFallback("de-CH", "de")]
      [LocalizationAlias("gsw", "de")]
      public partial class SplitCatalog;
      """;

      AdditionalText[] files =
      [
         new InMemoryAdditionalText("SplitCat.en.json", """{"ping":"Pong EN"}"""),
         new InMemoryAdditionalText("SplitCat.de.json", """{"ping":"Pong DE"}""")
      ];

      var compiled = GeneratorTestDriver.CompileAndEmit(
         "ContainersDemoProject",
         primarySource,
         files,
         additionalSources: [("SplitCatalog.Fallbacks.cs", secondarySource)]);

      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();
      await Assert.That(compiled.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(4);

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("ContainersDemo.ContainerProbe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("Pong DE|Pong DE|Pong DE|Pong EN");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task SupportsContractsOnlyLibraryConsumedByHostProjectWithGeneratedCatalog()
   {
      var contractsOnlySource = """
      using Beskar.Localization.Contracts.Models;

      namespace DomainContracts;

      public static class DomainMessages
      {
         public static LocalizedMessage CreateWelcome(string user)
            => LocalizedMessage.Create("domain.welcome", LocalizationArgument.String("user", user));
      }
      """;

      var contractsProject = GeneratorTestDriver.CompileAndEmit("DomainContractsProject", contractsOnlySource, []);
      await Assert.That(contractsProject.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
      await Assert.That(contractsProject.RunResult.Results[0].GeneratedSources).IsEmpty();

      var hostSource = """
      using Beskar.Localization.Contracts.Attributes;
      using Beskar.Localization.Runtime;
      using DomainContracts;

      namespace HostConsumer;

      [LocalizationCatalog(BaseName = "Domain", DefaultLocale = "en")]
      public partial class DomainCatalog;

      public static class ConsumerProbe
      {
         public static string Run()
         {
            var registry = new CompositeLocalizationCatalogRegistry([DomainCatalog.Instance]);
            var formatter = new DefaultLocalizationFormatter(registry);
            var msg = DomainMessages.CreateWelcome("Marvin");
            return formatter.ResolveMessage("de", msg);
         }
      }
      """;

      AdditionalText[] hostFiles =
      [
         new InMemoryAdditionalText("Domain.en.json", """{"domain":{"welcome":"Welcome, {user}!"}}"""),
         new InMemoryAdditionalText("Domain.de.json", """{"domain":{"welcome":"Willkommen, {user}!"}}""")
      ];

      var hostProject = GeneratorTestDriver.CompileAndEmit(
         "HostConsumerProject",
         hostSource,
         hostFiles,
         additionalReferences: [contractsProject.Reference]);

      await Assert.That(hostProject.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();

      var loadContext = GeneratorTestDriver.CreateIsolatedLoadContext(contractsProject.AssemblyBytes, hostProject.AssemblyBytes);

      try
      {
         var hostAsm = loadContext.Assemblies.Single(static a => a.GetName().Name == "HostConsumerProject");
         var result = (string)hostAsm.GetType("HostConsumer.ConsumerProbe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("Willkommen, Marvin!");
      }
      finally
      {
         loadContext.Unload();
      }
   }
}
