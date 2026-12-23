using System.Buffers;
using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Formatting;
using Beskar.Localization.Negotiation;
using Beskar.Localization.Runtime;
using Beskar.Localization.Tests.Fixtures;

namespace Beskar.Localization.Tests;

public sealed class ConcurrencyAndEdgeCaseTests
{
   [Test]
   public async Task HandlesConcurrentFormattingOverridesNegotiationAndCultureCachingWithoutRaces()
   {
      var overrides = new InMemoryLocalizationOverrideProvider(maxEntries: 128);
      var registry = new CompositeLocalizationCatalogRegistry([TestCatalog.Instance, PoCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry, overrideProvider: overrides);
      var supported = TestCatalog.Instance.SupportedLocales.ToArray();

      var tasks = new Task[16];

      for (var worker = 0; worker < tasks.Length; worker++)
      {
         var workerId = worker;
         tasks[worker] = Task.Run(() =>
         {
            var charBuf = new ArrayBufferWriter<char>(256);
            var utf8Buf = new ArrayBufferWriter<byte>(256);

            for (var iter = 0; iter < 100; iter++)
            {
               var scope = $"tenant-{workerId % 4}";
               overrides.TrySetOverride("de", TestCatalog.Keys.StaticNotice, $"OK-{workerId % 4}", scope);
               overrides.TryGetOverride("de-AT", TestCatalog.Keys.StaticNotice, scope, out _);

               charBuf.ResetWrittenCount();
               utf8Buf.ResetWrittenCount();
               TestCatalog.For(TestCatalog.Locale.Pl).Orders.WriteItems(charBuf, iter % 30);
               TestCatalog.For(TestCatalog.Locale.Ar).Orders.WriteItemsUtf8(utf8Buf, iter % 120);

               var negotiated = AcceptLanguageNegotiator.Negotiate("pl;q=0.8, de-CH;q=0.9, en;q=0.5", supported, supported[0]);
               var culture = LocalizationCultureCache.Get(negotiated.Canonical.AsSpan());
               var text = formatter.Format(culture.Name.AsSpan(), TestCatalog.Keys.StaticNotice, scopeId: scope.AsSpan());

               if (charBuf.WrittenCount == 0 || utf8Buf.WrittenCount == 0 || string.IsNullOrEmpty(text))
               {
                  throw new InvalidOperationException("Unexpected empty localization output under concurrency.");
               }
            }
         });
      }

      await Task.WhenAll(tasks);
      await Assert.That(overrides.Count).IsLessThanOrEqualTo(128);
   }

   [Test]
   public async Task BoundsCultureCacheAndAcceptLanguageHeaderLengthAgainstAbuse()
   {
      for (var i = 0; i < 600; i++)
      {
         var culture = LocalizationCultureCache.Get($"xx-zz-{i}".AsSpan());
         await Assert.That(culture).IsNotNull();
      }

      var hugeHeader = string.Join(", ", Enumerable.Range(0, 120).Select(static i => $"x{i};q=0.1")) + ", de;q=0.9";
      LocaleTag[] supported =
      [
         LocaleTag.Parse("en", CultureInfo.InvariantCulture),
         LocaleTag.Parse("de", CultureInfo.InvariantCulture)
      ];
      var result = AcceptLanguageNegotiator.Negotiate(hugeHeader.AsSpan(), supported, supported[0]);

      await Assert.That(result.Canonical).IsEqualTo("en");
   }

   [Test]
   public async Task GuardsAgainstDeeplyNestedMaliciousRuntimeTemplates()
   {
      var sb = new StringBuilder();

      for (var i = 0; i < 24; i++)
      {
         sb.Append("{k, select, other{");
      }

      sb.Append("leaf");

      for (var i = 0; i < 24; i++)
      {
         sb.Append("}}");
      }

      var output = RuntimeMessageFormatter.FormatToString(sb.ToString(), "en", [LocalizationArgument.String("k", "other")]);
      await Assert.That(output).Contains("leaf");
   }
}
