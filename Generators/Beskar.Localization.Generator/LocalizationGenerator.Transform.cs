using System.Collections.Immutable;
using System.Globalization;
using Beskar.Localization.Generator.Helpers.Diagnostics;
using Beskar.Localization.Generator.Helpers.Memory;
using Beskar.Localization.Generator.Models;
using Beskar.Localization.Generator.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Beskar.Localization.Generator;

public sealed partial class LocalizationGenerator
{
   private static readonly HashSet<string> ReservedBoundMembers = new(StringComparer.Ordinal)
   {
      "Locale", "Tag", "Direction", "Culture", "ToString", "Equals", "GetHashCode", "GetType"
   };

   private static readonly HashSet<string> ReservedGroupMembers = new(StringComparer.Ordinal)
   {
      "ToString", "Equals", "GetHashCode", "GetType"
   };

   private static MaybeSpec<CatalogDeclarationSpec> TransformCatalogDeclaration(
      GeneratorAttributeSyntaxContext context,
      CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();

      if (context.TargetSymbol is not INamedTypeSymbol typeSymbol
         || context.TargetNode is not TypeDeclarationSyntax typeSyntax)
      {
         return DiagnosticBuilder<CatalogDeclarationSpec>.CreateEmpty();
      }

      using var diagnostics = DiagnosticBuilder<CatalogDeclarationSpec>.Create();
      var declLocation = LocationSpec.FromLocation(typeSyntax.Identifier.GetLocation());

      if (!AreTypeAndEnclosingTypesPartial(typeSyntax)
         || typeSymbol.IsGenericType
         || typeSymbol.IsStatic
         || typeSymbol.IsAbstract
         || typeSymbol.IsRefLikeType
         || typeSymbol.IsFileLocal
         || HasInvalidContainingType(typeSymbol))
      {
         diagnostics.Add("BLOC001", declLocation, DiagnosticSeverity.Error, typeSymbol.Name);
         return diagnostics.Build();
      }

      var catalogAttr = context.Attributes[0];
      var baseNameRaw = TryGetNamedArg<string>(catalogAttr, "BaseName", out var bn) && !string.IsNullOrWhiteSpace(bn)
         ? bn.Trim()
         : typeSymbol.Name;
      var baseName = NormalizeBaseName(baseNameRaw);

      var defaultLocaleRaw = TryGetNamedArg<string>(catalogAttr, "DefaultLocale", out var dl) && !string.IsNullOrEmpty(dl)
         ? dl
         : "en";

      if (!GeneratorLocaleHelper.TryCanonicalizeBcp47(defaultLocaleRaw, out var defaultCanonical, out var defaultNormalized, out _))
      {
         diagnostics.Add("BLOC002", declLocation, DiagnosticSeverity.Error, defaultLocaleRaw, "DefaultLocale");
         return diagnostics.Build();
      }

      var format = TryGetNamedArg<byte>(catalogAttr, "Format", out var fmt) ? fmt : (byte)0;
      var emitNestedGroups = !TryGetNamedArg<bool>(catalogAttr, "EmitNestedGroups", out var eng) || eng;
      var emitUtf8Methods = !TryGetNamedArg<bool>(catalogAttr, "EmitUtf8Methods", out var eu8) || eu8;
      var emitDynamicLookup = !TryGetNamedArg<bool>(catalogAttr, "EmitDynamicLookup", out var edl) || edl;
      var emitPseudoLocale = TryGetNamedArg<bool>(catalogAttr, "EmitPseudoLocale", out var epl) && epl;

      if (emitDynamicLookup && typeSymbol.TypeKind == TypeKind.Class && !HasAccessibleParameterlessConstructor(typeSymbol))
      {
         diagnostics.Add("BLOC001", declLocation, DiagnosticSeverity.Error, typeSymbol.Name);
         return diagnostics.Build();
      }

      var missingKeySeverity = TryGetNamedArg<byte>(catalogAttr, "MissingKeySeverity", out var mks) ? mks : (byte)0;
      var extraKeySeverity = TryGetNamedArg<byte>(catalogAttr, "ExtraKeySeverity", out var eks) ? eks : (byte)1;
      var missingPluralSeverity = TryGetNamedArg<byte>(catalogAttr, "MissingPluralCategorySeverity", out var mps) ? mps : (byte)1;
      var fuzzySeverity = TryGetNamedArg<byte>(catalogAttr, "FuzzyOrEmptySeverity", out var fzs) ? fzs : (byte)1;

      var requiredLocales = new List<string>();

      if (TryGetNamedStringArray(catalogAttr, "RequiredLocales", out var reqRaw))
      {
         for (var i = 0; i < reqRaw.Length; i++)
         {
            if (!GeneratorLocaleHelper.TryCanonicalizeBcp47(reqRaw[i], out _, out var normReq, out _))
            {
               diagnostics.Add("BLOC002", declLocation, DiagnosticSeverity.Error, reqRaw[i], "RequiredLocales");
            }
            else if (!requiredLocales.Contains(normReq, StringComparer.Ordinal))
            {
               requiredLocales.Add(normReq);
            }
         }
      }

      var aliases = new List<LocaleMappingSpec>();
      var fallbacks = new List<LocaleMappingSpec>();
      var allAttributes = typeSymbol.GetAttributes();

      for (var i = 0; i < allAttributes.Length; i++)
      {
         var attr = allAttributes[i];
         var attrSimpleName = attr.AttributeClass?.Name;

         if (attrSimpleName is not ("LocalizationAliasAttribute" or "LocalizationFallbackAttribute"))
         {
            continue;
         }

         var attrName = attr.AttributeClass!.ToDisplayString();

         if (attrName == AliasAttributeMetadataName && attr.ConstructorArguments.Length == 2)
         {
            var srcRaw = attr.ConstructorArguments[0].Value as string;
            var dstRaw = attr.ConstructorArguments[1].Value as string;

            if (!GeneratorLocaleHelper.TryCanonicalizeBcp47(srcRaw, out _, out var srcNorm, out _)
               || !GeneratorLocaleHelper.TryCanonicalizeBcp47(dstRaw, out _, out var dstNorm, out _))
            {
               diagnostics.Add("BLOC002", declLocation, DiagnosticSeverity.Error, $"{srcRaw} -> {dstRaw}", "LocalizationAlias");
               continue;
            }

            if (srcNorm == dstNorm)
            {
               diagnostics.Add("BLOC016", declLocation, DiagnosticSeverity.Error, typeSymbol.Name, srcNorm);
               continue;
            }

            aliases.Add(new LocaleMappingSpec(srcNorm, dstNorm));
         }
         else if (attrName == FallbackAttributeMetadataName && attr.ConstructorArguments.Length == 2)
         {
            var srcRaw = attr.ConstructorArguments[0].Value as string;
            var dstRaw = attr.ConstructorArguments[1].Value as string;

            if (!GeneratorLocaleHelper.TryCanonicalizeBcp47(srcRaw, out _, out var srcNorm, out _)
               || !GeneratorLocaleHelper.TryCanonicalizeBcp47(dstRaw, out _, out var dstNorm, out _))
            {
               diagnostics.Add("BLOC002", declLocation, DiagnosticSeverity.Error, $"{srcRaw} -> {dstRaw}", "LocalizationFallback");
               continue;
            }

            if (srcNorm == dstNorm)
            {
               diagnostics.Add("BLOC016", declLocation, DiagnosticSeverity.Error, typeSymbol.Name, srcNorm);
               continue;
            }

            fallbacks.Add(new LocaleMappingSpec(srcNorm, dstNorm));
         }
      }

      ValidateAcyclicMappings(typeSymbol.Name, fallbacks, declLocation, diagnostics);
      ValidateAcyclicMappings(typeSymbol.Name, aliases, declLocation, diagnostics);

      if (fallbacks.Count > 0 && aliases.Count > 0)
      {
         var combined = new List<LocaleMappingSpec>(fallbacks.Count + aliases.Count);
         combined.AddRange(fallbacks);
         combined.AddRange(aliases);
         ValidateAcyclicMappings(typeSymbol.Name, combined, declLocation, diagnostics);
      }

      if (diagnostics.HasErrors)
      {
         return diagnostics.Build();
      }

      var containingTypes = CollectContainingTypes(typeSymbol);
      var ns = typeSymbol.ContainingNamespace.IsGlobalNamespace
         ? string.Empty
         : typeSymbol.ContainingNamespace.ToDisplayString();

      var hintName = BuildHintFileName(ns, containingTypes, typeSymbol.Name);
      var keyword = GetTypeKeyword(typeSymbol);

      var spec = new CatalogDeclarationSpec(
         TypeName: typeSymbol.Name,
         Namespace: ns,
         Accessibility: GetAccessibilityKeyword(typeSymbol.DeclaredAccessibility),
         IsReadOnly: typeSymbol.IsReadOnly,
         TypeKeyword: keyword,
         HintFileName: hintName,
         ContainingTypes: new SequenceArray<ContainingTypeSpec>(containingTypes),
         BaseName: baseName,
         DefaultLocaleCanonical: defaultCanonical,
         DefaultLocaleNormalized: defaultNormalized,
         Format: format,
         RequiredLocales: new SequenceArray<string>(requiredLocales.ToArray()),
         Aliases: new SequenceArray<LocaleMappingSpec>(aliases.ToArray()),
         Fallbacks: new SequenceArray<LocaleMappingSpec>(fallbacks.ToArray()),
         EmitNestedGroups: emitNestedGroups,
         EmitUtf8Methods: emitUtf8Methods,
         EmitDynamicLookup: emitDynamicLookup,
         EmitPseudoLocale: emitPseudoLocale,
         MissingKeySeverity: missingKeySeverity,
         ExtraKeySeverity: extraKeySeverity,
         MissingPluralCategorySeverity: missingPluralSeverity,
         FuzzyOrEmptySeverity: fuzzySeverity,
         DeclarationLocation: declLocation);

      return diagnostics.Build(spec);
   }

   private static ParsedCatalogFileSpec ParseCatalogFile(AdditionalText file, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();

      var filePath = file.Path;
      var normalizedPath = NormalizePathSeparators(filePath);
      var fileName = GetLastPathSegment(normalizedPath);
      var normalizedDir = GetParentDirectoryPath(normalizedPath);
      var parentDir = GetLastPathSegment(normalizedDir);
      var grandparentDir = GetParentDirectoryName(normalizedDir);
      var isPo = fileName.EndsWith(".po", StringComparison.OrdinalIgnoreCase);
      var format = isPo ? (byte)2 : (byte)1;

      var extDot = fileName.LastIndexOf('.');
      var stem = extDot > 0 ? fileName.Substring(0, extDot) : fileName;
      var lastDot = stem.LastIndexOf('.');
      var hasExplicitBasePrefix = lastDot > 0;
      string inferredBase;
      string inferredLocaleRaw;
      string? alternateBase = null;
      string? alternateLocale = null;

      if (hasExplicitBasePrefix)
      {
         inferredBase = stem.Substring(0, lastDot);
         inferredLocaleRaw = stem.Substring(lastDot + 1);
      }
      else if (parentDir.Equals("LC_MESSAGES", StringComparison.OrdinalIgnoreCase) && grandparentDir.Length > 0)
      {
         inferredBase = stem;
         inferredLocaleRaw = grandparentDir;
      }
      else
      {
         var stemIsLocale = GeneratorLocaleHelper.TryCanonicalizeBcp47(stem, out _, out _, out _);
         var parentIsLocale = GeneratorLocaleHelper.TryCanonicalizeBcp47(parentDir, out _, out _, out _);

         if (stemIsLocale && !parentIsLocale)
         {
            inferredBase = parentDir;
            inferredLocaleRaw = stem;
         }
         else if (!stemIsLocale && parentIsLocale)
         {
            inferredBase = stem;
            inferredLocaleRaw = parentDir;
         }
         else if (stemIsLocale && parentIsLocale)
         {
            inferredBase = parentDir;
            inferredLocaleRaw = stem;
            alternateBase = stem;
            alternateLocale = parentDir;
         }
         else
         {
            inferredBase = parentDir;
            inferredLocaleRaw = stem;
         }
      }

      var sourceText = file.GetText(cancellationToken);
      var content = sourceText?.ToString() ?? string.Empty;

      if (isPo)
      {
         var normGuess = GeneratorLocaleHelper.TryCanonicalizeBcp47(inferredLocaleRaw, out _, out var normLoc, out _)
            ? normLoc
            : (alternateLocale is not null && GeneratorLocaleHelper.TryCanonicalizeBcp47(alternateLocale, out _, out var altNormLoc, out _)
               ? altNormLoc
               : string.Empty);

         var (entries, headerLang, diags) = GeneratorPoParser.Parse(
            filePath,
            content,
            normGuess,
            cancellationToken,
            preferHeaderLanguage: !hasExplicitBasePrefix);

         if (!string.IsNullOrEmpty(headerLang)
            && (!hasExplicitBasePrefix || string.IsNullOrEmpty(normGuess))
            && GeneratorLocaleHelper.TryCanonicalizeBcp47(headerLang, out _, out _, out _))
         {
            inferredLocaleRaw = headerLang!;

            if (alternateLocale is not null)
            {
               alternateLocale = headerLang!;
            }
         }

         return new ParsedCatalogFileSpec(
            filePath,
            fileName,
            normalizedDir,
            parentDir,
            hasExplicitBasePrefix,
            inferredBase,
            inferredLocaleRaw,
            alternateBase,
            alternateLocale,
            format,
            entries,
            diags);
      }
      else
      {
         var (entries, diags) = GeneratorJsonParser.Parse(filePath, content, cancellationToken);

         return new ParsedCatalogFileSpec(
            filePath,
            fileName,
            normalizedDir,
            parentDir,
            hasExplicitBasePrefix,
            inferredBase,
            inferredLocaleRaw,
            alternateBase,
            alternateLocale,
            format,
            entries,
            diags);
      }
   }

   private static MaybeSpec<MatchedCatalogInputSpec> MatchCatalogFiles(
      MaybeSpec<CatalogDeclarationSpec> declarationMaybe,
      ImmutableArray<ParsedCatalogFileSpec> allFiles,
      CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();

      if (!declarationMaybe.HasValue)
      {
         return new MaybeSpec<MatchedCatalogInputSpec>(false, default, declarationMaybe.Diagnostics);
      }

      var decl = declarationMaybe.Value;
      var matched = new List<ParsedCatalogFileSpec>();

      for (var i = 0; i < allFiles.Length; i++)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var file = allFiles[i];

         if (TryMatchCatalogFile(decl, file, out _))
         {
            matched.Add(file);
         }
      }

      if (matched.Count > 1)
      {
         matched.Sort(static (a, b) => string.CompareOrdinal(a.FilePath, b.FilePath));
      }

      return new MaybeSpec<MatchedCatalogInputSpec>(
         true,
         new MatchedCatalogInputSpec(decl, new SequenceArray<ParsedCatalogFileSpec>(matched.ToArray())),
         declarationMaybe.Diagnostics);
   }

   private static MaybeSpec<CompiledCatalogSpec> CompileCatalog(
      MaybeSpec<MatchedCatalogInputSpec> matchedMaybe,
      CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();

      using var diagnostics = DiagnosticBuilder<CompiledCatalogSpec>.Create();
      diagnostics.AddRange(matchedMaybe.Diagnostics);

      if (!matchedMaybe.HasValue)
      {
         return diagnostics.Build();
      }

      var decl = matchedMaybe.Value.Declaration;
      var candidateFiles = matchedMaybe.Value.MatchedFiles.Array;
      var matchedFiles = new List<(ParsedCatalogFileSpec File, string Canonical, string Normalized, bool IsRtl)>(candidateFiles.Length);
      var seenLocales = new Dictionary<string, string>(StringComparer.Ordinal);

      for (var i = 0; i < candidateFiles.Length; i++)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var file = candidateFiles[i];

         if (!TryMatchCatalogFile(decl, file, out var matchedLocaleRaw))
         {
            continue;
         }

         if (file.Diagnostics.Length > 0)
         {
            diagnostics.AddRange(file.Diagnostics);
         }

         if (!GeneratorLocaleHelper.TryCanonicalizeBcp47(matchedLocaleRaw, out var canonical, out var normalized, out var isRtl))
         {
            diagnostics.Add(
               "BLOC002",
               LocationSpec.FromAdditionalFile(file.FilePath, 0, 0, 0, 1),
               DiagnosticSeverity.Error,
               matchedLocaleRaw,
               file.FileName);
            continue;
         }

         if (seenLocales.TryGetValue(normalized, out var existingFile))
         {
            diagnostics.Add(
               "BLOC015",
               LocationSpec.FromAdditionalFile(file.FilePath, 0, 0, 0, 1),
               DiagnosticSeverity.Error,
               decl.TypeName,
               canonical,
               existingFile,
               file.FileName);
            continue;
         }

         seenLocales[normalized] = file.FileName;
         matchedFiles.Add((file, canonical, normalized, isRtl));
      }

      if (matchedFiles.Count == 0)
      {
         diagnostics.Add("BLOC003", decl.DeclarationLocation, DiagnosticSeverity.Error, decl.TypeName, decl.BaseName);
         return diagnostics.Build();
      }

      matchedFiles.Sort(static (a, b) => string.CompareOrdinal(a.Normalized, b.Normalized));

      var defaultIdx = -1;

      for (var i = 0; i < matchedFiles.Count; i++)
      {
         if (matchedFiles[i].Normalized == decl.DefaultLocaleNormalized)
         {
            defaultIdx = i;
            break;
         }
      }

      if (defaultIdx < 0)
      {
         diagnostics.Add("BLOC004", decl.DeclarationLocation, DiagnosticSeverity.Error, decl.DefaultLocaleCanonical, decl.TypeName);
         return diagnostics.Build();
      }

      var requiredLocales = decl.RequiredLocales.Array;

      for (var i = 0; i < requiredLocales.Length; i++)
      {
         if (!seenLocales.ContainsKey(requiredLocales[i]))
         {
            diagnostics.Add("BLOC017", decl.DeclarationLocation, DiagnosticSeverity.Error, decl.TypeName, requiredLocales[i]);
         }
      }

      var defaultFile = matchedFiles[defaultIdx].File;
      var defaultEntries = defaultFile.Entries.Array;
      var defaultEntryMap = new Dictionary<string, ParsedCatalogEntrySpec>(defaultEntries.Length, StringComparer.Ordinal);

      for (var i = 0; i < defaultEntries.Length; i++)
      {
         defaultEntryMap[defaultEntries[i].Key] = defaultEntries[i];
      }

      var entriesByLocale = new Dictionary<string, ParsedCatalogEntrySpec>[matchedFiles.Count];

      for (var i = 0; i < matchedFiles.Count; i++)
      {
         var fileEntries = matchedFiles[i].File.Entries.Array;
         var map = new Dictionary<string, ParsedCatalogEntrySpec>(fileEntries.Length, StringComparer.Ordinal);

         for (var j = 0; j < fileEntries.Length; j++)
         {
            map[fileEntries[j].Key] = fileEntries[j];
         }

         entriesByLocale[i] = map;
      }

      var missingKeyRoslynSev = ToRoslynSeverity(decl.MissingKeySeverity);
      var extraKeyRoslynSev = ToRoslynSeverity(decl.ExtraKeySeverity);
      var missingPluralRoslynSev = ToRoslynSeverity(decl.MissingPluralCategorySeverity);
      var fuzzyRoslynSev = ToRoslynSeverity(decl.FuzzyOrEmptySeverity);

      var missingKeysPerLocale = new List<string>[matchedFiles.Count];

      for (var i = 0; i < matchedFiles.Count; i++)
      {
         missingKeysPerLocale[i] = [];

         if (i == defaultIdx)
         {
            continue;
         }

         var localeCanonical = matchedFiles[i].Canonical;
         var localeFile = matchedFiles[i].File;

         foreach (var entry in localeFile.Entries.Array)
         {
            if (!defaultEntryMap.ContainsKey(entry.Key))
            {
               diagnostics.Add(
                  "BLOC008",
                  entry.Location,
                  extraKeyRoslynSev,
                  localeCanonical,
                  entry.Key,
                  decl.DefaultLocaleCanonical);
            }
         }
      }

      var sortedDefaultEntries = new ParsedCatalogEntrySpec[defaultEntries.Length];
      Array.Copy(defaultEntries, sortedDefaultEntries, defaultEntries.Length);
      Array.Sort(sortedDefaultEntries, static (a, b) => string.CompareOrdinal(a.Key, b.Key));

      var compiledMessages = new List<CompiledMessageSpec>(sortedDefaultEntries.Length);
      var flatMethodNames = new Dictionary<string, string>(StringComparer.Ordinal);
      var generatedCatalogMembers = new Dictionary<string, string>(StringComparer.Ordinal);
      var generatedKeyMembers = new Dictionary<string, string>(StringComparer.Ordinal);
      var scopedLeafNames = new Dictionary<string, string>(StringComparer.Ordinal);
      var includePseudo = decl.EmitPseudoLocale && !seenLocales.ContainsKey("qps-ploc");
      var totalLocaleCount = matchedFiles.Count + (includePseudo ? 1 : 0);

      for (var m = 0; m < sortedDefaultEntries.Length; m++)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var defaultEntry = sortedDefaultEntries[m];
         var key = defaultEntry.Key;

         if (defaultEntry.IsFuzzy || defaultEntry.Template.Length == 0)
         {
            diagnostics.Add("BLOC013", defaultEntry.Location, fuzzyRoslynSev, decl.DefaultLocaleCanonical, key);
         }

         var defaultHints = BuildHintMap(defaultEntry.ParameterHints);

         if (!MessageTemplateParser.TryParse(defaultEntry.Template, defaultHints, out var defaultNodes, out var defaultParseErr))
         {
            diagnostics.Add("BLOC011", defaultEntry.Location, DiagnosticSeverity.Error, decl.DefaultLocaleCanonical, key, defaultParseErr ?? "Invalid syntax");
            continue;
         }

         var defaultParams = ExtractParameters(defaultNodes, defaultHints, key, decl.DefaultLocaleCanonical, defaultEntry.Location, diagnostics);
         var defaultSelectBranches = ExtractSelectBranches(defaultNodes);

         ValidatePluralCategories(
            defaultNodes,
            decl.DefaultLocaleNormalized,
            decl.DefaultLocaleCanonical,
            key,
            defaultEntry.Location,
            missingPluralRoslynSev,
            diagnostics);

         var translations = new CompiledLocaleMessageSpec[totalLocaleCount];
         var hasPlural = false;
         var hasSelect = false;

         for (var pIdx = 0; pIdx < defaultParams.Count; pIdx++)
         {
            if (defaultParams[pIdx].IsUsedInPlural)
            {
               hasPlural = true;
            }

            if (defaultParams[pIdx].IsUsedInSelect)
            {
               hasSelect = true;
            }
         }

         for (var l = 0; l < matchedFiles.Count; l++)
         {
            if (l == defaultIdx)
            {
               translations[l] = new CompiledLocaleMessageSpec(l, defaultEntry.Template, defaultNodes, false);
               continue;
            }

            var locCanonical = matchedFiles[l].Canonical;
            var locNormalized = matchedFiles[l].Normalized;
            var locFile = matchedFiles[l].File;

            if (!entriesByLocale[l].TryGetValue(key, out var locEntry))
            {
               missingKeysPerLocale[l].Add(key);
               diagnostics.Add(
                  "BLOC007",
                  LocationSpec.FromAdditionalFile(locFile.FilePath, 0, 0, 0, 1),
                  missingKeyRoslynSev,
                  locCanonical,
                  key,
                  decl.DefaultLocaleCanonical);

               translations[l] = new CompiledLocaleMessageSpec(l, defaultEntry.Template, defaultNodes, true);
               continue;
            }

            if (locEntry.IsFuzzy || (locEntry.Template.Length == 0 && defaultEntry.Template.Length > 0))
            {
               diagnostics.Add("BLOC013", locEntry.Location, fuzzyRoslynSev, locCanonical, key);
            }

            var mergedHints = MergeHints(defaultHints, locEntry.ParameterHints);

            if (!MessageTemplateParser.TryParse(locEntry.Template, mergedHints, out var locNodes, out var locParseErr))
            {
               diagnostics.Add("BLOC011", locEntry.Location, DiagnosticSeverity.Error, locCanonical, key, locParseErr ?? "Invalid syntax");
               translations[l] = new CompiledLocaleMessageSpec(l, defaultEntry.Template, defaultNodes, true);
               continue;
            }

            var locParams = ExtractParameters(locNodes, mergedHints, key, locCanonical, locEntry.Location, diagnostics);
            ValidatePlaceholderCompatibility(
               defaultParams,
               locParams,
               decl.DefaultLocaleCanonical,
               locCanonical,
               key,
               locEntry.Location,
               diagnostics);

            ValidatePluralCategories(
               locNodes,
               locNormalized,
               locCanonical,
               key,
               locEntry.Location,
               missingPluralRoslynSev,
               diagnostics);

            ValidateSelectBranches(
               defaultSelectBranches,
               ExtractSelectBranches(locNodes),
               decl.DefaultLocaleCanonical,
               locCanonical,
               key,
               locEntry.Location,
               diagnostics);

            translations[l] = new CompiledLocaleMessageSpec(l, locEntry.Template, locNodes, false);
         }

         if (includePseudo)
         {
            var pseudoTemplate = GeneratorLocaleHelper.PseudoLocalizeStatic(defaultEntry.Template);
            var pseudoNodes = PseudoLocalizeNodes(defaultNodes);
            translations[matchedFiles.Count] = new CompiledLocaleMessageSpec(matchedFiles.Count, pseudoTemplate, pseudoNodes, false);
         }

         var segments = key.Split(['.'], StringSplitOptions.RemoveEmptyEntries);

         if (segments.Length == 0)
         {
            segments = ["Item"];
         }

         var groupSegments = new string[Math.Max(0, segments.Length - 1)];

         for (var g = 0; g < groupSegments.Length; g++)
         {
            groupSegments[g] = GeneratorLocaleHelper.ToPascalIdentifier(segments[g]);
         }

         var leafMethodName = GeneratorLocaleHelper.ToPascalIdentifier(segments[segments.Length - 1]);
         var flatMethodName = string.Concat(groupSegments) + leafMethodName;
         var keyConstantName = flatMethodName;

         if (flatMethodNames.TryGetValue(flatMethodName, out var existingFlatKey))
         {
            diagnostics.Add("BLOC014", defaultEntry.Location, DiagnosticSeverity.Error, key, decl.TypeName, flatMethodName, existingFlatKey);
            continue;
         }

         flatMethodNames[flatMethodName] = key;

         if (!TryRegisterGeneratedMember(generatedKeyMembers, keyConstantName, key, out var keyCollision)
            || !TryRegisterGeneratedMember(generatedKeyMembers, keyConstantName + "Key", key, out keyCollision))
         {
            diagnostics.Add("BLOC014", defaultEntry.Location, DiagnosticSeverity.Error, key, decl.TypeName, keyConstantName, keyCollision);
            continue;
         }

         var writeName = "Write" + flatMethodName;
         var writeUtf8Name = writeName + "Utf8";

         if (!TryRegisterGeneratedMember(generatedCatalogMembers, "Format" + flatMethodName, key, out var memberCollision)
            || !TryRegisterGeneratedMember(generatedCatalogMembers, writeName, key, out memberCollision)
            || (decl.EmitUtf8Methods && !TryRegisterGeneratedMember(generatedCatalogMembers, writeUtf8Name, key, out memberCollision)))
         {
            diagnostics.Add("BLOC014", defaultEntry.Location, DiagnosticSeverity.Error, key, decl.TypeName, flatMethodName, memberCollision);
            continue;
         }

         var scopedId = string.Join(".", groupSegments) + "::" + leafMethodName;

         if (scopedLeafNames.TryGetValue(scopedId, out var existingScopedKey))
         {
            diagnostics.Add("BLOC014", defaultEntry.Location, DiagnosticSeverity.Error, key, decl.TypeName, leafMethodName, existingScopedKey);
            continue;
         }

         scopedLeafNames[scopedId] = key;

         compiledMessages.Add(new CompiledMessageSpec(
            Key: key,
            FlatMethodName: flatMethodName,
            LeafMethodName: leafMethodName,
            KeyConstantName: keyConstantName,
            GroupPath: new SequenceArray<string>(groupSegments),
            Description: defaultEntry.Description,
            HasPlural: hasPlural,
            HasSelect: hasSelect,
            Parameters: new SequenceArray<CompiledParameterSpec>(defaultParams.ToArray()),
            Translations: new SequenceArray<CompiledLocaleMessageSpec>(translations)));
      }

      if (diagnostics.HasErrors)
      {
         return diagnostics.Build();
      }

      var compiledLocales = new CompiledLocaleSpec[totalLocaleCount];

      for (var i = 0; i < matchedFiles.Count; i++)
      {
         var m = matchedFiles[i];
         var translatedCount = sortedDefaultEntries.Length - missingKeysPerLocale[i].Count;
         var fallbackChain = ComputeFallbackChain(m.Normalized, decl.DefaultLocaleNormalized, decl.Fallbacks);

         compiledLocales[i] = new CompiledLocaleSpec(
            Index: i,
            CanonicalTag: m.Canonical,
            NormalizedTag: m.Normalized,
            EnumMemberName: GeneratorLocaleHelper.ToLocaleEnumMemberName(m.Canonical),
            IsDefault: i == defaultIdx,
            IsRightToLeft: m.IsRtl,
            IsPseudo: false,
            TranslatedKeyCount: translatedCount,
            MissingKeys: new SequenceArray<string>(missingKeysPerLocale[i].ToArray()),
            FallbackChain: new SequenceArray<string>(fallbackChain));
      }

      if (includePseudo)
      {
         compiledLocales[matchedFiles.Count] = new CompiledLocaleSpec(
            Index: matchedFiles.Count,
            CanonicalTag: "qps-ploc",
            NormalizedTag: "qps-ploc",
            EnumMemberName: "QpsPloc",
            IsDefault: false,
            IsRightToLeft: false,
            IsPseudo: true,
            TranslatedKeyCount: sortedDefaultEntries.Length,
            MissingKeys: [],
            FallbackChain: ["qps-ploc", decl.DefaultLocaleNormalized]);
      }

      var (rootGroups, rootMessageIndices) = BuildGroupTree(compiledMessages);
      ValidateGroupCollisions(decl.TypeName, decl.DeclarationLocation, decl.EmitNestedGroups, compiledMessages, rootGroups, rootMessageIndices, diagnostics);

      if (diagnostics.HasErrors)
      {
         return diagnostics.Build();
      }

      var renderDecl = new CatalogRenderDeclarationSpec(
         TypeName: decl.TypeName,
         Namespace: decl.Namespace,
         Accessibility: decl.Accessibility,
         IsReadOnly: decl.IsReadOnly,
         TypeKeyword: decl.TypeKeyword,
         HintFileName: decl.HintFileName,
         ContainingTypes: decl.ContainingTypes,
         BaseName: decl.BaseName,
         DefaultLocaleCanonical: decl.DefaultLocaleCanonical,
         DefaultLocaleNormalized: decl.DefaultLocaleNormalized,
         Aliases: decl.Aliases,
         Fallbacks: decl.Fallbacks,
         EmitNestedGroups: decl.EmitNestedGroups,
         EmitUtf8Methods: decl.EmitUtf8Methods,
         EmitDynamicLookup: decl.EmitDynamicLookup);

      var compiledSpec = new CompiledCatalogSpec(
         Declaration: renderDecl,
         Locales: new SequenceArray<CompiledLocaleSpec>(compiledLocales),
         DefaultLocaleIndex: defaultIdx,
         Messages: new SequenceArray<CompiledMessageSpec>(compiledMessages.ToArray()),
         RootGroups: rootGroups,
         RootMessageIndices: rootMessageIndices);

      return diagnostics.Build(compiledSpec);
   }

   private static bool TryRegisterGeneratedMember(
      Dictionary<string, string> table,
      string memberName,
      string key,
      out string existingKey)
   {
      if (table.TryGetValue(memberName, out existingKey!))
      {
         return false;
      }

      table[memberName] = key;
      existingKey = string.Empty;
      return true;
   }

   private static bool TryMatchCatalogFile(
      CatalogDeclarationSpec decl,
      ParsedCatalogFileSpec file,
      out string matchedLocale)
   {
      matchedLocale = string.Empty;

      if (decl.Format != 0 && decl.Format != file.Format)
      {
         return false;
      }

      var baseName = decl.BaseName;
      var hasSlash = baseName.IndexOf('/') >= 0;

      if (hasSlash)
      {
         if (file.HasExplicitBasePrefix)
         {
            var candidatePath = file.NormalizedDirectoryPath.Length == 0
               ? file.InferredBaseName
               : file.NormalizedDirectoryPath + "/" + file.InferredBaseName;

            if (PathEndsWithSegmentSequence(candidatePath, baseName))
            {
               matchedLocale = file.InferredLocale;
               return true;
            }

            return false;
         }

         if (PathEndsWithSegmentSequence(file.NormalizedDirectoryPath, baseName))
         {
            matchedLocale = file.InferredLocale;
            return true;
         }

         if (file.ParentDirectoryName.Equals("LC_MESSAGES", StringComparison.OrdinalIgnoreCase))
         {
            var grandparentPath = GetParentDirectoryPath(GetParentDirectoryPath(file.NormalizedDirectoryPath));
            var poCandidate = grandparentPath.Length == 0 ? file.InferredBaseName : grandparentPath + "/" + file.InferredBaseName;

            if (PathEndsWithSegmentSequence(poCandidate, baseName))
            {
               matchedLocale = file.InferredLocale;
               return true;
            }

            return false;
         }

         var parentPath = GetParentDirectoryPath(file.NormalizedDirectoryPath);
         var altBase = file.AlternateBaseName ?? file.InferredBaseName;
         var altLocale = file.AlternateLocale ?? file.InferredLocale;
         var localeFirstCandidate = parentPath.Length == 0 ? altBase : parentPath + "/" + altBase;

         if (PathEndsWithSegmentSequence(localeFirstCandidate, baseName))
         {
            matchedLocale = altLocale;
            return true;
         }

         return false;
      }

      if (file.InferredBaseName.Equals(baseName, StringComparison.OrdinalIgnoreCase))
      {
         matchedLocale = file.InferredLocale;
         return true;
      }

      if (!file.HasExplicitBasePrefix
         && file.AlternateBaseName is not null
         && file.AlternateLocale is not null
         && file.AlternateBaseName.Equals(baseName, StringComparison.OrdinalIgnoreCase))
      {
         matchedLocale = file.AlternateLocale;
         return true;
      }

      return false;
   }

   private static bool PathEndsWithSegmentSequence(string normalizedPath, string normalizedSuffix)
   {
      if (normalizedPath.Equals(normalizedSuffix, StringComparison.OrdinalIgnoreCase))
      {
         return true;
      }

      if (normalizedPath.Length <= normalizedSuffix.Length)
      {
         return false;
      }

      var prefixIdx = normalizedPath.Length - normalizedSuffix.Length - 1;
      return normalizedPath[prefixIdx] == '/'
         && normalizedPath.EndsWith(normalizedSuffix, StringComparison.OrdinalIgnoreCase);
   }

   private static string NormalizeBaseName(string raw)
      => NormalizePathSeparators(raw).Trim('/');

   private static string NormalizePathSeparators(string path)
   {
      if (path.Length == 0)
      {
         return string.Empty;
      }

      var normalized = path.Replace('\\', '/');

      while (normalized.Length > 1 && normalized[normalized.Length - 1] == '/')
      {
         normalized = normalized.Substring(0, normalized.Length - 1);
      }

      return normalized;
   }

   private static string GetLastPathSegment(string normalizedPath)
   {
      if (normalizedPath.Length == 0)
      {
         return string.Empty;
      }

      var slash = normalizedPath.LastIndexOf('/');
      return slash >= 0 ? normalizedPath.Substring(slash + 1) : normalizedPath;
   }

   private static string GetParentDirectoryPath(string normalizedPath)
   {
      if (normalizedPath.Length == 0)
      {
         return string.Empty;
      }

      var slash = normalizedPath.LastIndexOf('/');
      return slash > 0 ? normalizedPath.Substring(0, slash) : string.Empty;
   }

   private static string GetParentDirectoryName(string normalizedPath)
      => GetLastPathSegment(GetParentDirectoryPath(normalizedPath));

   private static Dictionary<string, PlaceholderParameterType>? BuildHintMap(SequenceArray<ParsedPlaceholderHintSpec> hints)
   {
      var arr = hints.Array;

      if (arr.Length == 0)
      {
         return null;
      }

      var map = new Dictionary<string, PlaceholderParameterType>(arr.Length, StringComparer.Ordinal);

      for (var i = 0; i < arr.Length; i++)
      {
         if (MessageTemplateParser.TryParseTypeKeyword(arr[i].TypeName, out var parsedType))
         {
            map[arr[i].Name] = parsedType;
         }
      }

      return map;
   }

   private static Dictionary<string, PlaceholderParameterType>? MergeHints(
      Dictionary<string, PlaceholderParameterType>? defaultHints,
      SequenceArray<ParsedPlaceholderHintSpec> localeHints)
   {
      if (defaultHints is null && localeHints.Length == 0)
      {
         return null;
      }

      var map = defaultHints is null
         ? new Dictionary<string, PlaceholderParameterType>(StringComparer.Ordinal)
         : new Dictionary<string, PlaceholderParameterType>(defaultHints, StringComparer.Ordinal);

      var arr = localeHints.Array;

      for (var i = 0; i < arr.Length; i++)
      {
         if (MessageTemplateParser.TryParseTypeKeyword(arr[i].TypeName, out var parsedType))
         {
            map[arr[i].Name] = parsedType;
         }
      }

      return map;
   }

   private static List<CompiledParameterSpec> ExtractParameters(
      SequenceArray<MessageNodeSpec> nodes,
      Dictionary<string, PlaceholderParameterType>? hints,
      string key,
      string localeCanonical,
      LocationSpec? location,
      DiagnosticBuilder<CompiledCatalogSpec> diagnostics)
   {
      var map = new Dictionary<string, CompiledParameterSpec>(StringComparer.Ordinal);
      var order = new List<string>();
      var usedParamNames = new HashSet<string>(StringComparer.Ordinal);

      Walk(nodes);

      var result = new List<CompiledParameterSpec>(order.Count);

      for (var i = 0; i < order.Count; i++)
      {
         var p = map[order[i]];

         if (hints is not null && hints.TryGetValue(p.Name, out var hinted))
         {
            p = p with { ParamType = hinted };
         }

         result.Add(p);
      }

      return result;

      void Walk(SequenceArray<MessageNodeSpec> list)
      {
         var arr = list.Array;

         for (var i = 0; i < arr.Length; i++)
         {
            var node = arr[i];

            if (node.Kind == MessageNodeKind.Placeholder)
            {
               RegisterParam(node.Text, node.InferredType, isPlural: false, isSelect: false, node.Format);
            }
            else if (node.Kind is MessageNodeKind.Plural or MessageNodeKind.SelectOrdinal)
            {
               RegisterParam(node.Text, node.InferredType, isPlural: true, isSelect: false, null);
               var branches = node.Branches.Array;

               for (var b = 0; b < branches.Length; b++)
               {
                  Walk(branches[b].Children);
               }
            }
            else if (node.Kind == MessageNodeKind.Select)
            {
               RegisterParam(node.Text, PlaceholderParameterType.String, isPlural: false, isSelect: true, null);
               var branches = node.Branches.Array;

               for (var b = 0; b < branches.Length; b++)
               {
                  Walk(branches[b].Children);
               }
            }
         }
      }

      void RegisterParam(string name, PlaceholderParameterType type, bool isPlural, bool isSelect, string? format)
      {
         if (!map.TryGetValue(name, out var existing))
         {
            var csName = GeneratorLocaleHelper.ToCamelParameterName(name);
            var candidate = csName;
            var suffix = 2;

            while (!usedParamNames.Add(candidate))
            {
               candidate = csName + suffix.ToString(CultureInfo.InvariantCulture);
               suffix++;
            }

            map[name] = new CompiledParameterSpec(name, candidate, type, isPlural, isSelect, format);
            order.Add(name);
            return;
         }

         var resolvedType = existing.ParamType;

         if (resolvedType == PlaceholderParameterType.String && type != PlaceholderParameterType.String)
         {
            resolvedType = type;
         }
         else if (type != PlaceholderParameterType.String && resolvedType != type)
         {
            if (IsNumericCompatible(resolvedType, type))
            {
               resolvedType = PromoteNumeric(resolvedType, type);
            }
            else
            {
               diagnostics.Add(
                  "BLOC010",
                  location,
                  DiagnosticSeverity.Error,
                  localeCanonical,
                  key,
                  name,
                  type.ToString(),
                  resolvedType.ToString());
            }
         }

         map[name] = existing with
         {
            ParamType = resolvedType,
            IsUsedInPlural = existing.IsUsedInPlural || isPlural,
            IsUsedInSelect = existing.IsUsedInSelect || isSelect,
            DefaultFormat = existing.DefaultFormat ?? format
         };
      }
   }

   private static void ValidatePlaceholderCompatibility(
      List<CompiledParameterSpec> defaultParams,
      List<CompiledParameterSpec> localeParams,
      string defaultLocale,
      string targetLocale,
      string key,
      LocationSpec? location,
      DiagnosticBuilder<CompiledCatalogSpec> diagnostics)
   {
      var defMap = new Dictionary<string, CompiledParameterSpec>(defaultParams.Count, StringComparer.Ordinal);

      for (var i = 0; i < defaultParams.Count; i++)
      {
         defMap[defaultParams[i].Name] = defaultParams[i];
      }

      var locMap = new Dictionary<string, CompiledParameterSpec>(localeParams.Count, StringComparer.Ordinal);

      for (var i = 0; i < localeParams.Count; i++)
      {
         locMap[localeParams[i].Name] = localeParams[i];
      }

      for (var i = 0; i < defaultParams.Count; i++)
      {
         var dp = defaultParams[i];

         if (!locMap.TryGetValue(dp.Name, out var lp))
         {
            diagnostics.Add(
               "BLOC009",
               location,
               DiagnosticSeverity.Error,
               targetLocale,
               key,
               defaultLocale,
               $"missing placeholder '{{{dp.Name}}}'");
            continue;
         }

         if (lp.ParamType != dp.ParamType
            && !(lp.ParamType == PlaceholderParameterType.String && !lp.IsUsedInSelect && !dp.IsUsedInSelect)
            && !IsNumericCompatible(dp.ParamType, lp.ParamType))
         {
            diagnostics.Add(
               "BLOC010",
               location,
               DiagnosticSeverity.Error,
               targetLocale,
               key,
               dp.Name,
               lp.ParamType.ToString(),
               dp.ParamType.ToString());
         }
      }

      for (var i = 0; i < localeParams.Count; i++)
      {
         var lp = localeParams[i];

         if (!defMap.ContainsKey(lp.Name))
         {
            diagnostics.Add(
               "BLOC009",
               location,
               DiagnosticSeverity.Error,
               targetLocale,
               key,
               defaultLocale,
               $"unexpected extra placeholder '{{{lp.Name}}}'");
         }
      }
   }

   private static void ValidatePluralCategories(
      SequenceArray<MessageNodeSpec> nodes,
      string normalizedLocale,
      string canonicalLocale,
      string key,
      LocationSpec? location,
      DiagnosticSeverity severity,
      DiagnosticBuilder<CompiledCatalogSpec> diagnostics)
   {
      if (severity == DiagnosticSeverity.Hidden)
      {
         return;
      }

      var required = GeneratorLocaleHelper.GetRequiredCardinalCategories(normalizedLocale);
      Walk(nodes);

      void Walk(SequenceArray<MessageNodeSpec> list)
      {
         var arr = list.Array;

         for (var i = 0; i < arr.Length; i++)
         {
            var node = arr[i];

            if (node.Kind == MessageNodeKind.Plural)
            {
               var present = new HashSet<string>(StringComparer.Ordinal);
               var branches = node.Branches.Array;

               for (var b = 0; b < branches.Length; b++)
               {
                  if (!branches[b].IsExactNumeric)
                  {
                     present.Add(branches[b].Selector);
                  }

                  Walk(branches[b].Children);
               }

               for (var r = 0; r < required.Length; r++)
               {
                  if (!present.Contains(required[r]))
                  {
                     diagnostics.Add(
                        "BLOC012",
                        location,
                        severity,
                        canonicalLocale,
                        key,
                        node.Text,
                        required[r]);
                  }
               }
            }
            else if (node.Kind is MessageNodeKind.Select or MessageNodeKind.SelectOrdinal)
            {
               var branches = node.Branches.Array;

               for (var b = 0; b < branches.Length; b++)
               {
                  Walk(branches[b].Children);
               }
            }
         }
      }
   }

   private static Dictionary<string, HashSet<string>> ExtractSelectBranches(SequenceArray<MessageNodeSpec> nodes)
   {
      var map = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
      Walk(nodes);
      return map;

      void Walk(SequenceArray<MessageNodeSpec> list)
      {
         var arr = list.Array;

         for (var i = 0; i < arr.Length; i++)
         {
            var node = arr[i];

            if (node.Kind == MessageNodeKind.Select)
            {
               if (!map.TryGetValue(node.Text, out var set))
               {
                  set = new HashSet<string>(StringComparer.Ordinal);
                  map[node.Text] = set;
               }

               var branches = node.Branches.Array;

               for (var b = 0; b < branches.Length; b++)
               {
                  set.Add(branches[b].Selector);
                  Walk(branches[b].Children);
               }
            }
            else if (node.Kind is MessageNodeKind.Plural or MessageNodeKind.SelectOrdinal)
            {
               var branches = node.Branches.Array;

               for (var b = 0; b < branches.Length; b++)
               {
                  Walk(branches[b].Children);
               }
            }
         }
      }
   }

   private static void ValidateSelectBranches(
      Dictionary<string, HashSet<string>> defaultBranches,
      Dictionary<string, HashSet<string>> localeBranches,
      string defaultLocale,
      string targetLocale,
      string key,
      LocationSpec? location,
      DiagnosticBuilder<CompiledCatalogSpec> diagnostics)
   {
      foreach (var pair in defaultBranches)
      {
         if (!localeBranches.TryGetValue(pair.Key, out var targetSet))
         {
            continue;
         }

         foreach (var branch in pair.Value)
         {
            if (!targetSet.Contains(branch))
            {
               diagnostics.AddWarning("BLOC018", location, targetLocale, key, pair.Key, branch, defaultLocale);
            }
         }
      }
   }

   private static SequenceArray<MessageNodeSpec> PseudoLocalizeNodes(SequenceArray<MessageNodeSpec> nodes, bool wrapTopLevel = true)
   {
      var arr = nodes.Array;
      var list = new List<MessageNodeSpec>(arr.Length + (wrapTopLevel ? 2 : 0));

      if (wrapTopLevel)
      {
         list.Add(new MessageNodeSpec(MessageNodeKind.Literal, "[!! ", null, PlaceholderParameterType.String, 0, []));
      }

      for (var i = 0; i < arr.Length; i++)
      {
         var node = arr[i];

         if (node.Kind == MessageNodeKind.Literal)
         {
            list.Add(node with { Text = GeneratorLocaleHelper.PseudoLocalizeStatic(node.Text, wrapBrackets: false) });
         }
         else if (node.Branches.Length > 0)
         {
            var branches = node.Branches.Array;
            var mappedBranches = new MessageBranchSpec[branches.Length];

            for (var b = 0; b < branches.Length; b++)
            {
               mappedBranches[b] = branches[b] with { Children = PseudoLocalizeNodes(branches[b].Children, wrapTopLevel: false) };
            }

            list.Add(node with { Branches = new SequenceArray<MessageBranchSpec>(mappedBranches) });
         }
         else
         {
            list.Add(node);
         }
      }

      if (wrapTopLevel)
      {
         list.Add(new MessageNodeSpec(MessageNodeKind.Literal, " !!]", null, PlaceholderParameterType.String, 0, []));
      }

      return new SequenceArray<MessageNodeSpec>(list.ToArray());
   }

   private static (SequenceArray<CompiledGroupSpec> RootGroups, SequenceArray<int> RootMessages) BuildGroupTree(
      List<CompiledMessageSpec> messages)
   {
      var root = new MutableGroup(string.Empty, string.Empty);

      for (var i = 0; i < messages.Count; i++)
      {
         var path = messages[i].GroupPath.Array;

         if (path.Length == 0)
         {
            root.MessageIndices.Add(i);
            continue;
         }

         var current = root;
         var structPrefix = string.Empty;

         for (var depth = 0; depth < path.Length; depth++)
         {
            var seg = path[depth];
            structPrefix += seg;

            if (!current.Children.TryGetValue(seg, out var child))
            {
               child = new MutableGroup(seg, structPrefix + "Group");
               current.Children[seg] = child;
            }

            current = child;
         }

         current.MessageIndices.Add(i);
      }

      return (FreezeChildren(root), new SequenceArray<int>(root.MessageIndices.ToArray()));
   }

   private static SequenceArray<CompiledGroupSpec> FreezeChildren(MutableGroup parent)
   {
      if (parent.Children.Count == 0)
      {
         return [];
      }

      var sortedKeys = new string[parent.Children.Count];
      var keyIdx = 0;

      foreach (var k in parent.Children.Keys)
      {
         sortedKeys[keyIdx++] = k;
      }

      Array.Sort(sortedKeys, StringComparer.Ordinal);
      var list = new CompiledGroupSpec[sortedKeys.Length];

      for (var i = 0; i < sortedKeys.Length; i++)
      {
         var g = parent.Children[sortedKeys[i]];
         list[i] = new CompiledGroupSpec(
            g.Name,
            g.StructName,
            new SequenceArray<int>(g.MessageIndices.ToArray()),
            FreezeChildren(g));
      }

      return new SequenceArray<CompiledGroupSpec>(list);
   }

   private static void ValidateGroupCollisions(
      string catalogTypeName,
      LocationSpec? fallbackLocation,
      bool emitNestedGroups,
      List<CompiledMessageSpec> messages,
      SequenceArray<CompiledGroupSpec> rootGroups,
      SequenceArray<int> rootMessageIndices,
      DiagnosticBuilder<CompiledCatalogSpec> diagnostics)
   {
      var rootGroupNames = new HashSet<string>(StringComparer.Ordinal);
      var rootMemberOwners = new Dictionary<string, string>(StringComparer.Ordinal);
      var groupStructOwners = new Dictionary<string, string>(StringComparer.Ordinal);
      var rgArr = rootGroups.Array;

      for (var i = 0; i < rgArr.Length; i++)
      {
         var group = rgArr[i];
         rootGroupNames.Add(group.Name);

         if (emitNestedGroups)
         {
            rootMemberOwners[group.Name] = group.Name + ".*";

            if (ReservedBoundMembers.Contains(group.Name))
            {
               diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, group.Name + ".*", catalogTypeName, group.Name, $"Bound.{group.Name}");
            }
         }

         ValidateSingleGroup(group, group.Name);
      }

      var rmArr = rootMessageIndices.Array;

      for (var i = 0; i < rmArr.Length; i++)
      {
         var msg = messages[rmArr[i]];

         if (rootGroupNames.Contains(msg.LeafMethodName))
         {
            diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, msg.Key, catalogTypeName, msg.LeafMethodName, msg.LeafMethodName + ".*");
         }

         if (emitNestedGroups)
         {
            if (ReservedBoundMembers.Contains(msg.LeafMethodName))
            {
               diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, msg.Key, catalogTypeName, msg.LeafMethodName, $"Bound.{msg.LeafMethodName}");
            }

            if (!TryRegisterGeneratedMember(rootMemberOwners, msg.LeafMethodName, msg.Key, out var rootCol)
               || !TryRegisterGeneratedMember(rootMemberOwners, "Write" + msg.LeafMethodName, msg.Key, out rootCol)
               || !TryRegisterGeneratedMember(rootMemberOwners, "Write" + msg.LeafMethodName + "Utf8", msg.Key, out rootCol))
            {
               diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, msg.Key, catalogTypeName, msg.LeafMethodName, rootCol);
            }
         }
      }

      void ValidateSingleGroup(CompiledGroupSpec group, string groupPathLabel)
      {
         if (emitNestedGroups && !TryRegisterGeneratedMember(groupStructOwners, group.StructName, groupPathLabel, out var existingGroupPath))
         {
            diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, groupPathLabel + ".*", catalogTypeName, group.StructName, existingGroupPath + ".*");
         }

         var childNames = new HashSet<string>(StringComparer.Ordinal);
         var groupMemberOwners = new Dictionary<string, string>(StringComparer.Ordinal);
         var children = group.ChildGroups.Array;

         for (var c = 0; c < children.Length; c++)
         {
            childNames.Add(children[c].Name);

            if (emitNestedGroups)
            {
               groupMemberOwners[children[c].Name] = groupPathLabel + "." + children[c].Name + ".*";

               if (ReservedGroupMembers.Contains(children[c].Name))
               {
                  diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, groupPathLabel + "." + children[c].Name, catalogTypeName, children[c].Name, $"object.{children[c].Name}");
               }
            }

            ValidateSingleGroup(children[c], groupPathLabel + "." + children[c].Name);
         }

         var indices = group.MessageIndices.Array;

         for (var m = 0; m < indices.Length; m++)
         {
            var msg = messages[indices[m]];

            if (childNames.Contains(msg.LeafMethodName))
            {
               diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, msg.Key, catalogTypeName, msg.LeafMethodName, msg.Key + ".*");
            }

            if (emitNestedGroups)
            {
               if (ReservedGroupMembers.Contains(msg.LeafMethodName))
               {
                  diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, msg.Key, catalogTypeName, msg.LeafMethodName, $"object.{msg.LeafMethodName}");
               }

               if (!TryRegisterGeneratedMember(groupMemberOwners, msg.LeafMethodName, msg.Key, out var groupCol)
                  || !TryRegisterGeneratedMember(groupMemberOwners, "Write" + msg.LeafMethodName, msg.Key, out groupCol)
                  || !TryRegisterGeneratedMember(groupMemberOwners, "Write" + msg.LeafMethodName + "Utf8", msg.Key, out groupCol))
               {
                  diagnostics.Add("BLOC014", fallbackLocation, DiagnosticSeverity.Error, msg.Key, catalogTypeName, msg.LeafMethodName, groupCol);
               }
            }
         }
      }
   }

   private static string[] ComputeFallbackChain(
      string normalizedLocale,
      string defaultNormalized,
      SequenceArray<LocaleMappingSpec> customFallbacks)
   {
      var chain = new List<string> { normalizedLocale };
      var seen = new HashSet<string>(StringComparer.Ordinal) { normalizedLocale };
      var map = new Dictionary<string, string>(StringComparer.Ordinal);
      var fbArr = customFallbacks.Array;

      for (var i = 0; i < fbArr.Length; i++)
      {
         map[fbArr[i].Source] = fbArr[i].Target;
      }

      var cursor = normalizedLocale;

      for (var hop = 0; hop < 8; hop++)
      {
         if (map.TryGetValue(cursor, out var customNext) && seen.Add(customNext))
         {
            chain.Add(customNext);
            cursor = customNext;
            continue;
         }

         var parent = GeneratorLocaleHelper.GetParent(cursor);

         if (parent is not null && seen.Add(parent))
         {
            chain.Add(parent);
            cursor = parent;
            continue;
         }

         break;
      }

      if (seen.Add(defaultNormalized))
      {
         chain.Add(defaultNormalized);
      }

      return chain.ToArray();
   }

   private static void ValidateAcyclicMappings(
      string typeName,
      List<LocaleMappingSpec> mappings,
      LocationSpec? location,
      DiagnosticBuilder<CatalogDeclarationSpec> diagnostics)
   {
      if (mappings.Count == 0)
      {
         return;
      }

      var map = new Dictionary<string, string>(StringComparer.Ordinal);

      for (var i = 0; i < mappings.Count; i++)
      {
         map[mappings[i].Source] = mappings[i].Target;
      }

      for (var i = 0; i < mappings.Count; i++)
      {
         var visited = new HashSet<string>(StringComparer.Ordinal) { mappings[i].Source };
         var cursor = mappings[i].Target;

         while (map.TryGetValue(cursor, out var next))
         {
            if (!visited.Add(next))
            {
               diagnostics.Add("BLOC016", location, DiagnosticSeverity.Error, typeName, mappings[i].Source);
               break;
            }

            cursor = next;
         }
      }
   }

   private static bool IsNumericCompatible(PlaceholderParameterType a, PlaceholderParameterType b)
      => IsNumeric(a) && IsNumeric(b);

   private static bool IsNumeric(PlaceholderParameterType t)
      => t is PlaceholderParameterType.Int32 or PlaceholderParameterType.Int64 or PlaceholderParameterType.Double or PlaceholderParameterType.Decimal;

   private static PlaceholderParameterType PromoteNumeric(PlaceholderParameterType a, PlaceholderParameterType b)
   {
      if (a == PlaceholderParameterType.Decimal || b == PlaceholderParameterType.Decimal)
      {
         return PlaceholderParameterType.Decimal;
      }

      if (a == PlaceholderParameterType.Double || b == PlaceholderParameterType.Double)
      {
         return PlaceholderParameterType.Double;
      }

      if (a == PlaceholderParameterType.Int64 || b == PlaceholderParameterType.Int64)
      {
         return PlaceholderParameterType.Int64;
      }

      return PlaceholderParameterType.Int32;
   }

   private static bool AreTypeAndEnclosingTypesPartial(TypeDeclarationSyntax syntax)
   {
      SyntaxNode? current = syntax;

      while (current is TypeDeclarationSyntax typeDecl)
      {
         if (!IsPartialType(typeDecl))
         {
            return false;
         }

         current = typeDecl.Parent;
      }

      return true;
   }

   private static bool IsPartialType(TypeDeclarationSyntax syntax)
   {
      for (var i = 0; i < syntax.Modifiers.Count; i++)
      {
         if (syntax.Modifiers[i].IsKind(SyntaxKind.PartialKeyword))
         {
            return true;
         }
      }

      return false;
   }

   private static bool HasInvalidContainingType(INamedTypeSymbol symbol)
   {
      var current = symbol.ContainingType;

      while (current is not null)
      {
         if (current.IsGenericType || current.IsFileLocal)
         {
            return true;
         }

         current = current.ContainingType;
      }

      return false;
   }

   private static bool HasAccessibleParameterlessConstructor(INamedTypeSymbol symbol)
   {
      var ctors = symbol.InstanceConstructors;

      for (var i = 0; i < ctors.Length; i++)
      {
         var ctor = ctors[i];

         if (ctor.Parameters.Length == 0 && ctor.DeclaredAccessibility != Accessibility.NotApplicable)
         {
            return true;
         }
      }

      return false;
   }

   private static string GetTypeKeyword(INamedTypeSymbol symbol)
   {
      if (symbol.IsRecord)
      {
         return symbol.TypeKind == TypeKind.Struct ? "record struct" : "record";
      }

      return symbol.TypeKind == TypeKind.Struct ? "struct" : "class";
   }

   private static ContainingTypeSpec[] CollectContainingTypes(INamedTypeSymbol symbol)
   {
      var list = new List<ContainingTypeSpec>();
      var current = symbol.ContainingType;

      while (current is not null)
      {
         list.Add(new ContainingTypeSpec(
            GetAccessibilityKeyword(current.DeclaredAccessibility),
            current.IsReadOnly,
            GetTypeKeyword(current),
            current.Name));
         current = current.ContainingType;
      }

      list.Reverse();
      return list.ToArray();
   }

   private static string BuildHintFileName(string ns, ContainingTypeSpec[] containingTypes, string typeName)
   {
      var parts = new List<string>();

      if (!string.IsNullOrEmpty(ns))
      {
         parts.Add(ns);
      }

      for (var i = 0; i < containingTypes.Length; i++)
      {
         parts.Add(containingTypes[i].Name);
      }

      parts.Add(typeName);
      return string.Join(".", parts) + ".Localization.g.cs";
   }

   private sealed class MutableGroup(string name, string structName)
   {
      public string Name { get; } = name;
      public string StructName { get; } = structName;
      public List<int> MessageIndices { get; } = [];
      public Dictionary<string, MutableGroup> Children { get; } = new(StringComparer.Ordinal);
   }
}
