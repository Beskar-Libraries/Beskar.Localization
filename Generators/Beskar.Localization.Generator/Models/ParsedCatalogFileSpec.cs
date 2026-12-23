using Beskar.Localization.Generator.Helpers.Diagnostics;
using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct ParsedCatalogFileSpec(
   string FilePath,
   string FileName,
   string NormalizedDirectoryPath,
   string ParentDirectoryName,
   bool HasExplicitBasePrefix,
   string InferredBaseName,
   string InferredLocale,
   string? AlternateBaseName,
   string? AlternateLocale,
   byte Format,
   SequenceArray<ParsedCatalogEntrySpec> Entries,
   SequenceArray<DiagnosticSpec> Diagnostics);
