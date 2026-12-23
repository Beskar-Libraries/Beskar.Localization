using System.Globalization;
using System.Text;
using System.Text.Json;
using Beskar.Localization.Adapters.Tests.Fixtures;
using Beskar.Localization.AspNetCore;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Runtime;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Beskar.Localization.Adapters.Tests;

public sealed class LocalizedProblemDetailsWriterExhaustiveTests
{
   [Test]
   public async Task ValidatesNullGuardsOnLocalizedProblemDetailsWriter()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry);
      var ctx = new DefaultHttpContext();

      await Assert.That(async () => await LocalizedProblemDetailsWriter.WriteLocalizedProblemAsync(null!, formatter, "k")).Throws<ArgumentNullException>();
      await Assert.That(async () => await LocalizedProblemDetailsWriter.WriteLocalizedProblemAsync(ctx, null!, "k")).Throws<ArgumentNullException>();
      await Assert.That(async () => await LocalizedProblemDetailsWriter.WriteProblemAsync(null!, LocaleTag.English, "T")).Throws<ArgumentNullException>();
      await Assert.That(async () => await LocalizedProblemDetailsWriter.WriteProblemAsync(ctx, LocaleTag.English, null!)).Throws<ArgumentNullException>();
      await Assert.That(async () => await LocalizedProblemDetailsWriter.WriteProblemAsync(ctx, LocaleTag.English, "T", type: null!)).Throws<ArgumentNullException>();
   }

   [Test]
   [Arguments(400)]
   [Arguments(401)]
   [Arguments(403)]
   [Arguments(404)]
   [Arguments(409)]
   [Arguments(422)]
   [Arguments(429)]
   [Arguments(500)]
   [Arguments(503)]
   public async Task WritesValidRfc9457JsonHeadersAndContentLengthAcrossStatusCodes(int statusCode)
   {
      var ctx = new DefaultHttpContext();
      var body = new MemoryStream();
      ctx.Response.Body = body;
      ctx.Request.Path = "/api/orders";

      await LocalizedProblemDetailsWriter.WriteProblemAsync(
         ctx,
         LocaleTag.Parse("de", CultureInfo.InvariantCulture),
         "Fehler",
         detail: "Details",
         statusCode: statusCode,
         type: "https://beskar.dev/problems/custom");

      var bytes = body.ToArray();
      using var doc = JsonDocument.Parse(bytes);
      var root = doc.RootElement;

      await Assert.That(ctx.Response.StatusCode).IsEqualTo(statusCode);
      await Assert.That(ctx.Response.ContentType).IsEqualTo("application/problem+json; charset=utf-8");
      await Assert.That(ctx.Response.Headers.ContentLanguage.ToString()).IsEqualTo("de");
      await Assert.That(ctx.Response.ContentLength).IsEqualTo(bytes.Length);
      await Assert.That(root.GetProperty("status").GetInt32()).IsEqualTo(statusCode);
      await Assert.That(root.GetProperty("type").GetString()).IsEqualTo("https://beskar.dev/problems/custom");
      await Assert.That(root.GetProperty("title").GetString()).IsEqualTo("Fehler");
      await Assert.That(root.GetProperty("detail").GetString()).IsEqualTo("Details");
      await Assert.That(root.GetProperty("instance").GetString()).IsEqualTo("/api/orders");
      await Assert.That(root.GetProperty("language").GetString()).IsEqualTo("de");
      await Assert.That(root.TryGetProperty("errors", out _)).IsFalse();
   }

   [Test]
   public async Task OmitsOptionalFieldsNormalizesEmptyLocaleAndHandlesErrorsDictionaryEdgeCases()
   {
      var ctxNoOptional = new DefaultHttpContext();
      var bodyNoOptional = new MemoryStream();
      ctxNoOptional.Response.Body = bodyNoOptional;

      await LocalizedProblemDetailsWriter.WriteProblemAsync(
         ctxNoOptional,
         LocaleTag.Empty,
         "Bad Request",
         detail: "",
         errors: new Dictionary<string, string[]>());

      using (var doc = JsonDocument.Parse(bodyNoOptional.ToArray()))
      {
         var root = doc.RootElement;
         await Assert.That(root.GetProperty("language").GetString()).IsEqualTo("en");
         await Assert.That(root.TryGetProperty("detail", out _)).IsFalse();
         await Assert.That(root.TryGetProperty("instance", out _)).IsFalse();
         await Assert.That(root.TryGetProperty("errors", out _)).IsFalse();
      }

      var ctxErrors = new DefaultHttpContext();
      var bodyErrors = new MemoryStream();
      ctxErrors.Response.Body = bodyErrors;
      ctxErrors.Request.Path = "/v1/submit";

      var errors = new Dictionary<string, string[]>
      {
         [""] = ["General \"quoted\" \\ <err>\nline2"],
         ["nullList"] = null!,
         ["multi"] = ["First", null!, "🚀 Unicode"]
      };

      await LocalizedProblemDetailsWriter.WriteProblemAsync(
         ctxErrors,
         LocaleTag.Parse("en", CultureInfo.InvariantCulture),
         "Validation <\"failed\">",
         detail: "Line1\tLine2",
         statusCode: StatusCodes.Status422UnprocessableEntity,
         errors: errors);

      using (var doc = JsonDocument.Parse(bodyErrors.ToArray()))
      {
         var errObj = doc.RootElement.GetProperty("errors");
         await Assert.That(errObj.GetProperty("_")[0].GetString()).IsEqualTo("General \"quoted\" \\ <err>\nline2");
         await Assert.That(errObj.GetProperty("nullList").GetArrayLength()).IsEqualTo(0);
         await Assert.That(errObj.GetProperty("multi")[0].GetString()).IsEqualTo("First");
         await Assert.That(errObj.GetProperty("multi")[1].ValueKind).IsEqualTo(JsonValueKind.Null);
         await Assert.That(errObj.GetProperty("multi")[2].GetString()).IsEqualTo("🚀 Unicode");
      }
   }

   [Test]
   public async Task UsesActiveTenantScopeWithoutDetailKeyAndDefaultsToEnglishWhenMiddlewareDidNotRun()
   {
      var overrides = new InMemoryLocalizationOverrideProvider();
      overrides.TrySetOverride("de", AdapterCatalog.Keys.ProblemForbiddenTitle, "Mandant Verboten", scopeId: "acme");

      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry, overrideProvider: overrides);

      var ctxScoped = new DefaultHttpContext();
      var bodyScoped = new MemoryStream();
      ctxScoped.Response.Body = bodyScoped;
      ctxScoped.Items[typeof(ILocalizationContext)] = LocalizationContext.FromTag("de".AsSpan(), "acme");

      await LocalizedProblemDetailsWriter.WriteLocalizedProblemAsync(
         ctxScoped,
         formatter,
         AdapterCatalog.Keys.ProblemForbiddenTitle,
         statusCode: StatusCodes.Status403Forbidden);

      using (var doc = JsonDocument.Parse(bodyScoped.ToArray()))
      {
         await Assert.That(doc.RootElement.GetProperty("title").GetString()).IsEqualTo("Mandant Verboten");
         await Assert.That(doc.RootElement.GetProperty("language").GetString()).IsEqualTo("de");
         await Assert.That(doc.RootElement.TryGetProperty("detail", out _)).IsFalse();
      }

      var ctxNoMiddleware = new DefaultHttpContext();
      var bodyNoMiddleware = new MemoryStream();
      ctxNoMiddleware.Response.Body = bodyNoMiddleware;

      await LocalizedProblemDetailsWriter.WriteLocalizedProblemAsync(
         ctxNoMiddleware,
         formatter,
         AdapterCatalog.Keys.ProblemForbiddenTitle);

      using (var doc = JsonDocument.Parse(bodyNoMiddleware.ToArray()))
      {
         await Assert.That(doc.RootElement.GetProperty("title").GetString()).IsEqualTo("Forbidden");
         await Assert.That(doc.RootElement.GetProperty("language").GetString()).IsEqualTo("en");
      }
   }

   [Test]
   public async Task GuardsHasStartedHandlesOversizedPayloadsAndHonorsCancellation()
   {
      var startedCtx = new DefaultHttpContext();
      var startedFeature = new StartedHttpResponseFeature();
      startedCtx.Features.Set<IHttpResponseFeature>(startedFeature);

      await LocalizedProblemDetailsWriter.WriteProblemAsync(startedCtx, LocaleTag.English, "Ignored", statusCode: 500);
      await Assert.That(startedFeature.StatusCode).IsEqualTo(StatusCodes.Status200OK);
      await Assert.That(startedFeature.Headers.Count).IsEqualTo(0);

      var largeCtx = new DefaultHttpContext();
      var largeBody = new MemoryStream();
      largeCtx.Response.Body = largeBody;
      var bigDetail = new string('X', 12_000);

      await LocalizedProblemDetailsWriter.WriteProblemAsync(largeCtx, LocaleTag.English, "Huge", detail: bigDetail);

      using (var doc = JsonDocument.Parse(largeBody.ToArray()))
      {
         await Assert.That(doc.RootElement.GetProperty("detail").GetString()!.Length).IsEqualTo(12_000);
      }

      var cancelCtx = new DefaultHttpContext();
      cancelCtx.Response.Body = new MemoryStream();
      using var cts = new CancellationTokenSource();
      cts.Cancel();

      await Assert.That(async () => await LocalizedProblemDetailsWriter.WriteProblemAsync(cancelCtx, LocaleTag.English, "Canceled", cancellationToken: cts.Token)).Throws<OperationCanceledException>();
   }
}
