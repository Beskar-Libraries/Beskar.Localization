using System.Buffers;
using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Tests.Fixtures;

namespace Beskar.Localization.Tests;

public sealed class CompiledCatalogRuntimeTests
{
   [Test]
   public async Task WritesIdenticalCharAndUtf8OutputsAcrossTypedPlaceholders()
   {
      var id = Guid.Parse("11111111-2222-3333-4444-555555555555", CultureInfo.InvariantCulture);
      var date = new DateOnly(2026, 12, 23);
      var charWriter = new ArrayBufferWriter<char>(256);
      var utf8Writer = new ArrayBufferWriter<byte>(256);

      var de = TestCatalog.For("de-CH");
      de.Orders.WriteReceipt(charWriter, id, 1234.50m, date, true);
      de.Orders.WriteReceiptUtf8(utf8Writer, id, 1234.50m, date, true);

      var charResult = charWriter.WrittenSpan.ToString();
      var utf8Result = Encoding.UTF8.GetString(utf8Writer.WrittenSpan);

      await Assert.That(de.Locale).IsEqualTo(TestCatalog.Locale.De);
      await Assert.That(charResult).IsEqualTo(utf8Result);
      await Assert.That(charResult).Contains("11111111-2222-3333-4444-555555555555");
      await Assert.That(charResult).Contains("2026-12-23");
      await Assert.That(charResult).Contains("aktiv=true");
   }

   [Test]
   public async Task EvaluatesCompiledPluralsOffsetsSelectAndOrdinals()
   {
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Items(0)).IsEqualTo("No items");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Items(1)).IsEqualTo("1 item");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Items(5)).IsEqualTo("5 items");

      await Assert.That(TestCatalog.For(TestCatalog.Locale.Pl).Orders.Items(1)).IsEqualTo("1 pozycja");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.Pl).Orders.Items(3)).IsEqualTo("3 pozycje");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.Pl).Orders.Items(5)).IsEqualTo("5 pozycji");

      await Assert.That(TestCatalog.For(TestCatalog.Locale.Ar).Orders.Items(0)).IsEqualTo("لا عناصر");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.Ar).Orders.Items(1)).IsEqualTo("عنصر واحد");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.Ar).Orders.Items(2)).IsEqualTo("عنصران");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.Ar).Orders.Items(5)).IsEqualTo("5 عناصر");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.Ar).Orders.Items(15)).IsEqualTo("15 عنصراً");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.Ar).Orders.Items(100)).IsEqualTo("100 عنصر");

      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Social(0, "Ada")).IsEqualTo("None");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Social(1, "Ada")).IsEqualTo("Ada");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Social(2, "Ada")).IsEqualTo("Ada + 1 other");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Social(4, "Ada")).IsEqualTo("Ada + 3 others");

      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Rank(1)).IsEqualTo("1st");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Rank(2)).IsEqualTo("2nd");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Rank(3)).IsEqualTo("3rd");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Rank(11)).IsEqualTo("11th");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Orders.Rank(23)).IsEqualTo("23rd");

      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Inbox("female", 1)).IsEqualTo("She has 1 msg");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Inbox("male", 2)).IsEqualTo("He has 2 msgs");
      await Assert.That(TestCatalog.For(TestCatalog.Locale.En).Inbox("unknown", 3)).IsEqualTo("They have 3 msgs");
   }

   [Test]
   public async Task SupportsHtmlEscapingInCompiledWriteMethods()
   {
      var charWriter = new ArrayBufferWriter<char>(128);
      var utf8Writer = new ArrayBufferWriter<byte>(128);

      TestCatalog.For(TestCatalog.Locale.En).WriteWelcome(charWriter, "<b>Ada</b>", TextEscapeMode.Html);
      TestCatalog.For(TestCatalog.Locale.En).WriteWelcomeUtf8(utf8Writer, "<b>Ada</b>", TextEscapeMode.Html);

      await Assert.That(charWriter.WrittenSpan.ToString()).IsEqualTo("Hello, &lt;b&gt;Ada&lt;/b&gt;!");
      await Assert.That(Encoding.UTF8.GetString(utf8Writer.WrittenSpan)).IsEqualTo("Hello, &lt;b&gt;Ada&lt;/b&gt;!");
   }

   [Test]
   public async Task NegotiatesAcceptLanguageAndAliasesAndImplementsPolymorphicCatalog()
   {
      var ar = TestCatalog.FromAcceptLanguage("ar-EG;q=0.9, en;q=0.5");
      var deUtf8 = TestCatalog.FromAcceptLanguage("de-CH;q=0.9, en;q=0.5"u8);

      await Assert.That(ar.Locale).IsEqualTo(TestCatalog.Locale.Ar);
      await Assert.That(ar.Direction).IsEqualTo(TextDirection.RightToLeft);
      await Assert.That(deUtf8.Locale).IsEqualTo(TestCatalog.Locale.De);

      var catalog = TestCatalog.Instance;
      var report = catalog.GetCoverageReport();

      await Assert.That(report.IsComplete).IsTrue();
      await Assert.That(report.TotalKeys).IsEqualTo(7);
      await Assert.That(catalog.ContainsKey(TestCatalog.Keys.StaticNotice)).IsTrue();
      await Assert.That(catalog.ContainsLocale("ar")).IsTrue();
      await Assert.That(catalog.ContainsLocale("qps-ploc")).IsTrue();
      await Assert.That(TestCatalog.For(TestCatalog.Locale.QpsPloc).Welcome("Ada")).StartsWith("[!! ");
   }

   [Test]
   public async Task CompilesGettextPoCatalogWithMsgctxtAndMultiFormPlurals()
   {
      await Assert.That(PoCatalog.For(PoCatalog.Locale.En).Ui.Save()).IsEqualTo("Save");
      await Assert.That(PoCatalog.For(PoCatalog.Locale.Pl).Ui.Save()).IsEqualTo("Zapisz");
      await Assert.That(PoCatalog.For(PoCatalog.Locale.Pl).Ui.Files(1)).IsEqualTo("1 plik");
      await Assert.That(PoCatalog.For(PoCatalog.Locale.Pl).Ui.Files(3)).IsEqualTo("3 pliki");
      await Assert.That(PoCatalog.For(PoCatalog.Locale.Pl).Ui.Files(5)).IsEqualTo("5 plików");
   }
}
