using Beskar.Localization.Adapters.Tests.Fixtures;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Parsers;
using Beskar.Localization.Pipelines;
using Beskar.Localization.Runtime;
using Beskar.Pipelines.Contracts.Enums;
using Beskar.Pipelines.Contracts.Interfaces;
using Beskar.Pipelines.Contracts.Models;
using Beskar.Pipelines.DependencyInjection;
using Beskar.Pipelines.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.Adapters.Tests;

public sealed class PipelinesAdapterExhaustiveTests
{
   [Test]
   public async Task ValidatesNullGuardsAcrossPipelinesAdapter()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry);

      await Assert.That(() => new CatalogPipelineLocalizer(null!, registry)).Throws<ArgumentNullException>();
      await Assert.That(() => new CatalogPipelineLocalizer(formatter, null!)).Throws<ArgumentNullException>();
      await Assert.That(() => new CatalogPipelineLocalizer(null!, registry, null)).Throws<ArgumentNullException>();
      await Assert.That(() => new CatalogPipelineLocalizer(formatter, null!, null)).Throws<ArgumentNullException>();

      await Assert.That(() => LocalizedPipelineErrors.Validation(null!, "en", "C", "k")).Throws<ArgumentNullException>();
      await Assert.That(() => LocalizedPipelineErrors.Unauthorized(null!, "en", "C", "k")).Throws<ArgumentNullException>();
      await Assert.That(() => LocalizedPipelineErrors.Forbidden(null!, "en", "C", "k")).Throws<ArgumentNullException>();
      await Assert.That(() => LocalizedPipelineErrors.NotFound(null!, "en", "C", "k")).Throws<ArgumentNullException>();
      await Assert.That(() => LocalizedPipelineErrors.Conflict(null!, "en", "C", "k")).Throws<ArgumentNullException>();
      await Assert.That(() => LocalizedPipelineErrors.RateLimited(null!, "en", "C", "k", 10)).Throws<ArgumentNullException>();
      await Assert.That(() => LocalizedPipelineErrors.Unavailable(null!, "en", "C", "k")).Throws<ArgumentNullException>();
      await Assert.That(() => LocalizedPipelineErrors.Unexpected(null!, "en", "C", "k")).Throws<ArgumentNullException>();

      await Assert.That(() => ((PipelineContext)null!).GetLocaleTag()).Throws<ArgumentNullException>();
      await Assert.That(() => ((PipelineContext)null!).ToLocalizationContext()).Throws<ArgumentNullException>();
      await Assert.That(() => ((IPipelineBuilder)null!).UseBeskarLocalization()).Throws<ArgumentNullException>();
   }

   [Test]
   public async Task ExercisesCatalogPipelineLocalizerConstructorsNullInputsAndCustomFallback()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry);

      var defaultCtorLocalizer = new CatalogPipelineLocalizer(formatter, registry);
      await Assert.That(defaultCtorLocalizer.GetString("de", AdapterCatalog.Keys.AuthForbidden)).IsEqualTo("Zugriff verweigert.");
      await Assert.That(defaultCtorLocalizer.GetString("de", "ratelimit.exceeded")).Contains("Zu viele Anfragen");
      await Assert.That(defaultCtorLocalizer.GetString(null!, AdapterCatalog.Keys.AuthForbidden)).IsEqualTo("Access denied.");
      await Assert.That(defaultCtorLocalizer.GetString("en", null!)).IsEqualTo(string.Empty);
      await Assert.That(defaultCtorLocalizer.GetString("en", "")).IsEqualTo(string.Empty);

      var customFallback = new StubCustomPipelineLocalizer("CUSTOM");
      var withCustom = new CatalogPipelineLocalizer(formatter, registry, customFallback);

      var catalogHit = withCustom.GetString("de", AdapterCatalog.Keys.AuthForbidden);
      var fallbackHit = withCustom.GetString("de", "unknown.pipeline.key");
      var nullLangFallback = withCustom.GetString(null!, "unknown.pipeline.key");

      await Assert.That(catalogHit).IsEqualTo("Zugriff verweigert.");
      await Assert.That(fallbackHit).IsEqualTo("CUSTOM:de:unknown.pipeline.key");
      await Assert.That(nullLangFallback).IsEqualTo("CUSTOM::unknown.pipeline.key");
      await Assert.That(customFallback.CallCount).IsEqualTo(2);
   }

   [Test]
   public async Task FormatsArgumentsAcrossAllEightLocalizedPipelineErrorFactories()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry);
      LocalizationArgument[] args = [LocalizationArgument.String("resource", "/vault")];

      var e1 = LocalizedPipelineErrors.Validation(formatter, "de", "E1", AdapterCatalog.Keys.ProblemForbiddenDetail, args);
      var e2 = LocalizedPipelineErrors.Unauthorized(formatter, "de", "E2", AdapterCatalog.Keys.ProblemForbiddenDetail, args);
      var e3 = LocalizedPipelineErrors.Forbidden(formatter, "de", "E3", AdapterCatalog.Keys.ProblemForbiddenDetail, args);
      var e4 = LocalizedPipelineErrors.NotFound(formatter, "de", "E4", AdapterCatalog.Keys.ProblemForbiddenDetail, args);
      var e5 = LocalizedPipelineErrors.Conflict(formatter, "de", "E5", AdapterCatalog.Keys.ProblemForbiddenDetail, args);
      var e6 = LocalizedPipelineErrors.RateLimited(formatter, "de", "E6", AdapterCatalog.Keys.ProblemForbiddenDetail, 45, args);
      var e7 = LocalizedPipelineErrors.Unavailable(formatter, "de", "E7", AdapterCatalog.Keys.ProblemForbiddenDetail, null, args);
      var e8 = LocalizedPipelineErrors.Unexpected(formatter, "en", "E8", "missing.pipeline.key", args);

      var expectedDe = "Ressource /vault ist eingeschränkt.";
      await Assert.That(e1.Kind).IsEqualTo(PipelineErrorKind.Validation);
      await Assert.That(e1.Message).IsEqualTo(expectedDe);
      await Assert.That(e2.Kind).IsEqualTo(PipelineErrorKind.Unauthorized);
      await Assert.That(e2.Message).IsEqualTo(expectedDe);
      await Assert.That(e3.Kind).IsEqualTo(PipelineErrorKind.Forbidden);
      await Assert.That(e3.Message).IsEqualTo(expectedDe);
      await Assert.That(e4.Kind).IsEqualTo(PipelineErrorKind.NotFound);
      await Assert.That(e4.Message).IsEqualTo(expectedDe);
      await Assert.That(e5.Kind).IsEqualTo(PipelineErrorKind.Conflict);
      await Assert.That(e5.Message).IsEqualTo(expectedDe);
      await Assert.That(e6.Kind).IsEqualTo(PipelineErrorKind.RateLimited);
      await Assert.That(e6.RetryAfterSeconds).IsEqualTo(45);
      await Assert.That(e6.Message).IsEqualTo(expectedDe);
      await Assert.That(e7.Kind).IsEqualTo(PipelineErrorKind.Unavailable);
      await Assert.That(e7.RetryAfterSeconds).IsNull();
      await Assert.That(e7.Message).IsEqualTo(expectedDe);
      await Assert.That(e8.Kind).IsEqualTo(PipelineErrorKind.Unexpected);
      await Assert.That(e8.Message).IsEqualTo("missing.pipeline.key");
   }

   [Test]
   [Arguments(null, "en")]
   [Arguments("", "en")]
   [Arguments("   ", "en")]
   [Arguments("invalid_123456789", "en")]
   [Arguments("de_AT", "de-AT")]
   [Arguments("zh-hans-cn", "zh-Hans-CN")]
   public async Task ConvertsPipelineContextLanguageToLocaleTagAndLocalizationContext(string? language, string expectedCanonical)
   {
      var ctx = new PipelineContext { Language = language! };
      var tag = ctx.GetLocaleTag();
      var locCtxDefault = ctx.ToLocalizationContext();
      var locCtxWhitespace = ctx.ToLocalizationContext("   ");
      var locCtxScoped = ctx.ToLocalizationContext("tenant-7");

      await Assert.That(tag.Canonical).IsEqualTo(expectedCanonical);
      await Assert.That(locCtxDefault.Locale.Canonical).IsEqualTo(expectedCanonical);
      await Assert.That(locCtxDefault.ScopeId).IsNull();
      await Assert.That(locCtxWhitespace.ScopeId).IsNull();
      await Assert.That(locCtxScoped.ScopeId).IsEqualTo("tenant-7");
   }

   [Test]
   public async Task ConfiguresLanguageOptionsSyncCallbackAndPseudoOnlyFallbackInUseBeskarLocalization()
   {
      var callbackInvoked = false;
      var servicesNoSync = new ServiceCollection();
      servicesNoSync
         .AddBeskarLocalization()
         .AddCatalog(AdapterCatalog.Instance);
      servicesNoSync
         .AddBeskarPipelines()
         .UseBeskarLocalization(
            syncLanguageOptions: false,
            configureLanguageOptions: _ => callbackInvoked = true);

      using (var sp = servicesNoSync.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }))
      {
         var opts = sp.GetRequiredService<LanguageOptions>();
         await Assert.That(callbackInvoked).IsFalse();
         await Assert.That(opts.SupportedLanguages).DoesNotContain("ar");
      }

      var configuredInCallback = false;
      var servicesWithSync = new ServiceCollection();
      servicesWithSync
         .AddBeskarLocalization()
         .AddCatalog(AdapterCatalog.Instance);
      servicesWithSync
         .AddBeskarPipelines()
         .UseBeskarLocalization(
            syncLanguageOptions: true,
            configureLanguageOptions: o =>
            {
               configuredInCallback = true;
               o.DefaultLanguage = "de";
            });

      using (var sp = servicesWithSync.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }))
      {
         var opts = sp.GetRequiredService<LanguageOptions>();
         await Assert.That(configuredInCallback).IsTrue();
         await Assert.That(opts.DefaultLanguage).IsEqualTo("de");
      }

      var pseudoOnlyCatalog = RuntimeLocalizationCatalog.FromStrings(
         "PseudoOnly",
         "qps-ploc",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["qps-ploc"] = new Dictionary<string, string> { ["k"] = "v" }
         });

      var servicesPseudoOnly = new ServiceCollection();
      servicesPseudoOnly
         .AddBeskarLocalization()
         .AddCatalog(pseudoOnlyCatalog);
      servicesPseudoOnly
         .AddBeskarPipelines()
         .UseBeskarLocalization(syncLanguageOptions: true, includePseudoLocales: false);

      using (var sp = servicesPseudoOnly.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }))
      {
         var opts = sp.GetRequiredService<LanguageOptions>();
         await Assert.That(opts.SupportedLanguages.Count).IsEqualTo(1);
         await Assert.That(opts.SupportedLanguages[0]).IsEqualTo("qps-Ploc");
      }
   }
}
