using Beskar.Localization.Contracts.Attributes;

namespace Beskar.Localization.Benchmarks;

/// <summary>
/// Compile-time JSON catalog compiled across English, German, and Polish for throughput and allocation benchmarks.
/// </summary>
[LocalizationCatalog(BaseName = "BenchMessages", DefaultLocale = "en")]
public partial class BenchMessages;
