using Beskar.Localization.Generator.Helpers.Diagnostics;
using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct ParsedCatalogFileSpec(
   string FilePath,
   string FileName,
   string ParentDirectoryName,
   string InferredBaseName,
   string InferredLocale,
   byte Format,
   SequenceArray<ParsedCatalogEntrySpec> Entries,
   SequenceArray<DiagnosticSpec> Diagnostics);
