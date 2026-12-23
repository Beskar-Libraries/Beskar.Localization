using System.Globalization;
using System.Text;
using Beskar.Localization.Generator.Helpers.Code;
using Beskar.Localization.Generator.Helpers.Memory;
using Beskar.Localization.Generator.Models;
using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Rendering;

internal sealed class CatalogRenderer(
   SourceProductionContext context,
   CompiledCatalogSpec spec) : CodeRenderer(context)
{
   private static readonly char[] XmlEscapeChars = ['&', '<', '>', '\r', '\n'];

   private readonly CompiledCatalogSpec _spec = spec;
   private readonly StringBuilder _scratch = new(128);
   private int _tempVarCounter;

   protected override string Render()
   {
      Span<char> initialBuffer = stackalloc char[4096];
      Span<char> indentBuffer = stackalloc char[128];
      var writer = new CodeTextWriter(initialBuffer, indentBuffer);

      try
      {
         WriteSource(ref writer);
         return writer.ToString();
      }
      finally
      {
         writer.Dispose();
      }
   }

   private void WriteSource(ref CodeTextWriter writer)
   {
      var decl = _spec.Declaration;

      writer.WriteFileHeader(LocalizationGenerator.GeneratorName, LocalizationGenerator.GeneratorVersion);
      writer.WriteNamespace(decl.Namespace);

      var containingTypes = decl.ContainingTypes.Array;

      for (var i = 0; i < containingTypes.Length; i++)
      {
         var ct = containingTypes[i];
         var ro = ct.IsReadOnly ? " readonly" : string.Empty;
         writer.WriteLineInterpolated($"{ct.Accessibility}{ro} partial {ct.Keyword} {ct.Name}");
         writer.OpenBody();
      }

      var declRo = decl.IsReadOnly ? " readonly" : string.Empty;

      if (decl.EmitDynamicLookup)
      {
         writer.WriteLineInterpolated($"{decl.Accessibility}{declRo} partial {decl.TypeKeyword} {decl.TypeName} : global::Beskar.Localization.Contracts.Interfaces.ILocalizationCatalog");
      }
      else
      {
         writer.WriteLineInterpolated($"{decl.Accessibility}{declRo} partial {decl.TypeKeyword} {decl.TypeName}");
      }

      writer.OpenBody();

      WriteLocaleEnum(ref writer);
      WriteKeysClass(ref writer);
      WriteStaticMetadataFields(ref writer);
      WriteLocaleHelpers(ref writer);
      WriteMessageMethods(ref writer);

      if (decl.EmitNestedGroups)
      {
         WriteBoundAndGroupStructs(ref writer);
      }

      if (decl.EmitDynamicLookup)
      {
         WriteCatalogInterfaceImplementation(ref writer);
      }

      writer.CloseBody();

      for (var i = 0; i < containingTypes.Length; i++)
      {
         writer.CloseBody();
      }
   }

   private void WriteLocaleEnum(ref CodeTextWriter writer)
   {
      var locales = _spec.Locales.Array;
      var defaultLocale = locales[_spec.DefaultLocaleIndex];

      writer.WriteLine("/// <summary>Compile-time locales compiled into this catalog.</summary>");
      writer.WriteLine("public enum Locale : int");
      writer.OpenBody();

      for (var i = 0; i < locales.Length; i++)
      {
         var loc = locales[i];
         var comma = i < locales.Length - 1 ? "," : string.Empty;
         writer.WriteLineInterpolated($"/// <summary>BCP-47 locale <c>{EscapeXml(loc.CanonicalTag)}</c>.</summary>");
         writer.WriteLineInterpolated($"{loc.EnumMemberName} = {loc.Index}{comma}");
      }

      writer.CloseBody();
      writer.WriteLine();
      writer.WriteLineInterpolated($"/// <summary>The default compiled <see cref=\"Locale\"/> (<c>{EscapeXml(defaultLocale.CanonicalTag)}</c>).</summary>");
      writer.WriteLineInterpolated($"public const Locale DefaultLocaleValue = Locale.{defaultLocale.EnumMemberName};");
      writer.WriteLine();

      if (_spec.Declaration.EmitDynamicLookup)
      {
         writer.WriteLine("/// <summary>Singleton <see cref=\"global::Beskar.Localization.Contracts.Interfaces.ILocalizationCatalog\"/> instance.</summary>");
         writer.WriteLineInterpolated($"public static readonly {_spec.Declaration.TypeName} Instance = new();");
         writer.WriteLine();
      }
   }

   private void WriteKeysClass(ref CodeTextWriter writer)
   {
      var messages = _spec.Messages.Array;

      writer.WriteLine("/// <summary>Compile-time message key constants.</summary>");
      writer.WriteLine("public static class Keys");
      writer.OpenBody();

      for (var i = 0; i < messages.Length; i++)
      {
         var msg = messages[i];
         writer.WriteLineInterpolated($"/// <summary>Message key <c>{EscapeXml(msg.Key)}</c>.</summary>");
         writer.WriteLineInterpolated($"public const string {msg.KeyConstantName} = {EscapeCSharpString(msg.Key)};");
         writer.WriteLineInterpolated($"/// <summary>Strongly-typed <see cref=\"global::Beskar.Localization.Contracts.Models.LocalizationKey\"/> for <c>{EscapeXml(msg.Key)}</c>.</summary>");
         writer.WriteLineInterpolated($"public static readonly global::Beskar.Localization.Contracts.Models.LocalizationKey {msg.KeyConstantName}Key = new({EscapeCSharpString(msg.Key)});");

         if (i < messages.Length - 1)
         {
            writer.WriteLine();
         }
      }

      writer.CloseBody();
      writer.WriteLine();
   }

   private void WriteStaticMetadataFields(ref CodeTextWriter writer)
   {
      var locales = _spec.Locales.Array;
      var aliases = _spec.Declaration.Aliases.Array;
      var fallbacks = _spec.Declaration.Fallbacks.Array;
      var messages = _spec.Messages.Array;

      writer.WriteLine("private static readonly global::Beskar.Localization.Contracts.Models.LocaleTag[] s_supportedLocales =");
      writer.WriteLine("[");
      writer.UpIndent();

      for (var i = 0; i < locales.Length; i++)
      {
         var comma = i < locales.Length - 1 ? "," : string.Empty;
         writer.WriteLineInterpolated($"global::Beskar.Localization.Contracts.Models.LocaleTag.Parse({EscapeCSharpString(locales[i].CanonicalTag)}, global::System.Globalization.CultureInfo.InvariantCulture){comma}");
      }

      writer.DownIndent();
      writer.WriteLine("];");
      writer.WriteLine();

      writer.WriteLine("private static readonly global::System.Collections.Generic.KeyValuePair<string, string>[] s_aliases =");
      writer.WriteLine("[");
      writer.UpIndent();

      for (var i = 0; i < aliases.Length; i++)
      {
         var comma = i < aliases.Length - 1 ? "," : string.Empty;
         writer.WriteLineInterpolated($"new({EscapeCSharpString(aliases[i].Source)}, {EscapeCSharpString(aliases[i].Target)}){comma}");
      }

      writer.DownIndent();
      writer.WriteLine("];");
      writer.WriteLine();

      writer.WriteLine("private static readonly global::System.Collections.Generic.KeyValuePair<string, string>[] s_fallbacks =");
      writer.WriteLine("[");
      writer.UpIndent();

      for (var i = 0; i < fallbacks.Length; i++)
      {
         var comma = i < fallbacks.Length - 1 ? "," : string.Empty;
         writer.WriteLineInterpolated($"new({EscapeCSharpString(fallbacks[i].Source)}, {EscapeCSharpString(fallbacks[i].Target)}){comma}");
      }

      writer.DownIndent();
      writer.WriteLine("];");
      writer.WriteLine();

      if (!_spec.Declaration.EmitDynamicLookup)
      {
         return;
      }

      writer.WriteLine("private static readonly global::Beskar.Localization.Contracts.Models.LocaleDescriptor[] s_localeDescriptors =");
      writer.WriteLine("[");
      writer.UpIndent();

      for (var i = 0; i < locales.Length; i++)
      {
         var loc = locales[i];
         var comma = i < locales.Length - 1 ? "," : string.Empty;
         var dir = loc.IsRightToLeft ? "RightToLeft" : "LeftToRight";
         var chainItems = loc.FallbackChain.Array;
         var chainSb = new StringBuilder();
         chainSb.Append('[');

         for (var c = 0; c < chainItems.Length; c++)
         {
            if (c > 0)
            {
               chainSb.Append(", ");
            }

            chainSb.Append("global::Beskar.Localization.Contracts.Models.LocaleTag.Parse(");
            chainSb.Append(EscapeCSharpString(chainItems[c]));
            chainSb.Append(", global::System.Globalization.CultureInfo.InvariantCulture)");
         }

         chainSb.Append(']');

         writer.WriteLineInterpolated(
            $"new(s_supportedLocales[{loc.Index}], global::Beskar.Localization.Contracts.Enums.TextDirection.{dir}, {(loc.IsDefault ? "true" : "false")}, {messages.Length}, {loc.TranslatedKeyCount}, {chainSb.ToString()}){comma}");
      }

      writer.DownIndent();
      writer.WriteLine("];");
      writer.WriteLine();

      writer.WriteLine("private static readonly global::Beskar.Localization.Contracts.Models.CatalogKeyDescriptor[] s_keyDescriptors =");
      writer.WriteLine("[");
      writer.UpIndent();

      for (var i = 0; i < messages.Length; i++)
      {
         var msg = messages[i];
         var comma = i < messages.Length - 1 ? "," : string.Empty;
         var groupPath = string.Join(".", msg.GroupPath.Array);
         var paramsArr = msg.Parameters.Array;
         var paramsSb = new StringBuilder();
         paramsSb.Append('[');

         for (var p = 0; p < paramsArr.Length; p++)
         {
            if (p > 0)
            {
               paramsSb.Append(", ");
            }

            var param = paramsArr[p];
            var kindName = MapPlaceholderDescriptorKind(param);
            var fmtLit = param.DefaultFormat is null ? "null" : EscapeCSharpString(param.DefaultFormat);
            paramsSb.Append("new global::Beskar.Localization.Contracts.Models.PlaceholderDescriptor(");
            paramsSb.Append(EscapeCSharpString(param.Name));
            paramsSb.Append(", global::Beskar.Localization.Contracts.Enums.PlaceholderTypeKind.");
            paramsSb.Append(kindName);
            paramsSb.Append(", ");
            paramsSb.Append(fmtLit);
            paramsSb.Append(')');
         }

         paramsSb.Append(']');
         var descLit = msg.Description is null ? "null" : EscapeCSharpString(msg.Description);

         writer.WriteLineInterpolated(
            $"new({EscapeCSharpString(msg.Key)}, {EscapeCSharpString(msg.FlatMethodName)}, {EscapeCSharpString(groupPath)}, {paramsSb.ToString()}, {(msg.HasPlural ? "true" : "false")}, {(msg.HasSelect ? "true" : "false")}, {descLit}){comma}");
      }

      writer.DownIndent();
      writer.WriteLine("];");
      writer.WriteLine();
   }

   private void WriteLocaleHelpers(ref CodeTextWriter writer)
   {
      writer.WriteLine("/// <summary>Gets the canonical <see cref=\"global::Beskar.Localization.Contracts.Models.LocaleTag\"/> for <paramref name=\"locale\"/>.</summary>");
      writer.WriteLine("public static global::Beskar.Localization.Contracts.Models.LocaleTag GetLocaleTag(Locale locale)");
      writer.WriteLineInterpolated($"   => (uint)locale < (uint)s_supportedLocales.Length ? s_supportedLocales[(int)locale] : s_supportedLocales[{_spec.DefaultLocaleIndex}];");
      writer.WriteLine();

      writer.WriteLine("/// <summary>Gets the cached read-only <see cref=\"global::System.Globalization.CultureInfo\"/> for <paramref name=\"locale\"/>.</summary>");
      writer.WriteLine("public static global::System.Globalization.CultureInfo GetCulture(Locale locale)");
      writer.WriteLine("   => global::Beskar.Localization.Formatting.LocalizationCultureCache.Get(global::System.MemoryExtensions.AsSpan(GetLocaleTag(locale).Canonical));");
      writer.WriteLine();

      writer.WriteLine("/// <summary>Gets the writing direction for <paramref name=\"locale\"/>.</summary>");
      writer.WriteLine("public static global::Beskar.Localization.Contracts.Enums.TextDirection GetDirection(Locale locale)");
      writer.WriteLine("   => GetLocaleTag(locale).Direction;");
      writer.WriteLine();

      writer.WriteLine("/// <summary>Attempts to resolve a BCP-47 tag span into a compiled <see cref=\"Locale\"/> without allocating.</summary>");
      writer.WriteLine("public static bool TryResolveLocale(global::System.ReadOnlySpan<char> locale, out Locale result)");
      writer.OpenBody();
      writer.WriteLine("if (global::Beskar.Localization.Negotiation.AcceptLanguageNegotiator.TryResolveLocale(locale, s_supportedLocales, out var tag, s_aliases, s_fallbacks))");
      writer.OpenBody();
      writer.WriteLine("return TryMapLocaleTag(tag, out result);");
      writer.CloseBody();
      writer.WriteLine();
      writer.WriteLine("result = DefaultLocaleValue;");
      writer.WriteLine("return false;");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <summary>Resolves a BCP-47 tag span into a compiled <see cref=\"Locale\"/>, falling back to <see cref=\"DefaultLocaleValue\"/>.</summary>");
      writer.WriteLine("public static Locale ResolveLocale(global::System.ReadOnlySpan<char> locale)");
      writer.WriteLine("   => TryResolveLocale(locale, out var resolved) ? resolved : DefaultLocaleValue;");
      writer.WriteLine();

      writer.WriteLine("/// <summary>Negotiates the best compiled <see cref=\"Locale\"/> from an RFC 9110 <c>Accept-Language</c> character span.</summary>");
      writer.WriteLine("public static Locale NegotiateAcceptLanguage(global::System.ReadOnlySpan<char> acceptLanguageHeader)");
      writer.OpenBody();
      writer.WriteLineInterpolated($"var tag = global::Beskar.Localization.Negotiation.AcceptLanguageNegotiator.Negotiate(acceptLanguageHeader, s_supportedLocales, s_supportedLocales[{_spec.DefaultLocaleIndex}], s_aliases, s_fallbacks);");
      writer.WriteLine("return TryMapLocaleTag(tag, out var resolved) ? resolved : DefaultLocaleValue;");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <summary>Negotiates the best compiled <see cref=\"Locale\"/> from an RFC 9110 <c>Accept-Language</c> UTF-8 byte span.</summary>");
      writer.WriteLine("public static Locale NegotiateAcceptLanguage(global::System.ReadOnlySpan<byte> acceptLanguageHeaderUtf8)");
      writer.OpenBody();
      writer.WriteLineInterpolated($"var tag = global::Beskar.Localization.Negotiation.AcceptLanguageNegotiator.NegotiateUtf8(acceptLanguageHeaderUtf8, s_supportedLocales, s_supportedLocales[{_spec.DefaultLocaleIndex}], s_aliases, s_fallbacks);");
      writer.WriteLine("return TryMapLocaleTag(tag, out var resolved) ? resolved : DefaultLocaleValue;");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("private static bool TryMapLocaleTag(global::Beskar.Localization.Contracts.Models.LocaleTag tag, out Locale result)");
      writer.OpenBody();
      writer.WriteLine("for (var i = 0; i < s_supportedLocales.Length; i++)");
      writer.OpenBody();
      writer.WriteLine("if (s_supportedLocales[i] == tag)");
      writer.OpenBody();
      writer.WriteLine("result = (Locale)i;");
      writer.WriteLine("return true;");
      writer.CloseBody();
      writer.CloseBody();
      writer.WriteLine();
      writer.WriteLine("result = DefaultLocaleValue;");
      writer.WriteLine("return false;");
      writer.CloseBody();
      writer.WriteLine();

      if (_spec.Declaration.EmitNestedGroups)
      {
         writer.WriteLine("/// <summary>Creates a stack-only locale-bound fluent accessor for <paramref name=\"locale\"/>.</summary>");
         writer.WriteLine("public static Bound For(Locale locale) => new(locale);");
         writer.WriteLine();
         writer.WriteLine("/// <summary>Resolves <paramref name=\"locale\"/> and returns a stack-only locale-bound fluent accessor.</summary>");
         writer.WriteLine("public static Bound For(global::System.ReadOnlySpan<char> locale) => new(ResolveLocale(locale));");
         writer.WriteLine();
         writer.WriteLine("/// <summary>Negotiates an <c>Accept-Language</c> header and returns a stack-only locale-bound fluent accessor.</summary>");
         writer.WriteLine("public static Bound FromAcceptLanguage(global::System.ReadOnlySpan<char> acceptLanguageHeader) => new(NegotiateAcceptLanguage(acceptLanguageHeader));");
         writer.WriteLine();
         writer.WriteLine("/// <summary>Negotiates a UTF-8 <c>Accept-Language</c> header and returns a stack-only locale-bound fluent accessor.</summary>");
         writer.WriteLine("public static Bound FromAcceptLanguage(global::System.ReadOnlySpan<byte> acceptLanguageHeaderUtf8) => new(NegotiateAcceptLanguage(acceptLanguageHeaderUtf8));");
         writer.WriteLine();
      }
   }

   private void WriteMessageMethods(ref CodeTextWriter writer)
   {
      var messages = _spec.Messages.Array;
      var locales = _spec.Locales.Array;
      var emitUtf8 = _spec.Declaration.EmitUtf8Methods;

      for (var m = 0; m < messages.Length; m++)
      {
         var msg = messages[m];
         var paramSig = BuildParameterSignature(msg.Parameters, leadingComma: true);
         var paramPass = BuildParameterPassList(msg.Parameters, leadingComma: true);
         var docSummary = BuildMethodSummary(msg);

         writer.WriteLineInterpolated($"/// <summary>Writes {docSummary} directly into <paramref name=\"writer\"/> without heap allocation.</summary>");
         writer.WriteLineInterpolated($"public static void Write{msg.FlatMethodName}(global::System.Buffers.IBufferWriter<char> writer, Locale locale{paramSig}, global::Beskar.Localization.Contracts.Enums.TextEscapeMode escapeMode = global::Beskar.Localization.Contracts.Enums.TextEscapeMode.None)");
         writer.OpenBody();
         writer.WriteLine("global::System.ArgumentNullException.ThrowIfNull(writer);");
         writer.WriteLine();
         WriteLocaleSwitchBody(ref writer, msg, locales, isUtf8: false);
         writer.CloseBody();
         writer.WriteLine();

         if (emitUtf8)
         {
            writer.WriteLineInterpolated($"/// <summary>Writes {docSummary} directly as UTF-8 bytes into <paramref name=\"writer\"/> without heap allocation.</summary>");
            writer.WriteLineInterpolated($"public static void Write{msg.FlatMethodName}Utf8(global::System.Buffers.IBufferWriter<byte> writer, Locale locale{paramSig}, global::Beskar.Localization.Contracts.Enums.TextEscapeMode escapeMode = global::Beskar.Localization.Contracts.Enums.TextEscapeMode.None)");
            writer.OpenBody();
            writer.WriteLine("global::System.ArgumentNullException.ThrowIfNull(writer);");
            writer.WriteLine();
            WriteLocaleSwitchBody(ref writer, msg, locales, isUtf8: true);
            writer.CloseBody();
            writer.WriteLine();
         }

         writer.WriteLineInterpolated($"/// <summary>Formats {docSummary} into a localized string.</summary>");
         writer.WriteLineInterpolated($"public static string Format{msg.FlatMethodName}(Locale locale{paramSig})");
         writer.OpenBody();

         if (IsPureStaticLiteralMessage(msg))
         {
            writer.WriteLine("return locale switch");
            writer.OpenBody();
            var trans = msg.Translations.Array;

            for (var t = 0; t < trans.Length; t++)
            {
               if (trans[t].LocaleIndex == _spec.DefaultLocaleIndex)
               {
                  continue;
               }

               var loc = locales[trans[t].LocaleIndex];
               var literalText = ExtractPureLiteralText(trans[t].Nodes);
               writer.WriteLineInterpolated($"Locale.{loc.EnumMemberName} => {EscapeCSharpString(literalText)},");
            }

            var defaultText = ExtractPureLiteralText(trans[_spec.DefaultLocaleIndex].Nodes);
            writer.WriteLineInterpolated($"_ => {EscapeCSharpString(defaultText)}");
            writer.CloseBodySemicolon();
         }
         else
         {
            writer.WriteLine("var __buffer = global::Beskar.Localization.Formatting.CharBufferWriterPool.Rent();");
            writer.WriteLine();
            writer.WriteLine("try");
            writer.OpenBody();
            writer.WriteLineInterpolated($"Write{msg.FlatMethodName}(__buffer, locale{paramPass});");
            writer.WriteLine("return new string(__buffer.WrittenSpan);");
            writer.CloseBody();
            writer.WriteLine("finally");
            writer.OpenBody();
            writer.WriteLine("global::Beskar.Localization.Formatting.CharBufferWriterPool.Return(__buffer);");
            writer.CloseBody();
         }

         writer.CloseBody();
         writer.WriteLine();
      }
   }

   private void WriteLocaleSwitchBody(
      ref CodeTextWriter writer,
      CompiledMessageSpec msg,
      CompiledLocaleSpec[] locales,
      bool isUtf8)
   {
      var paramMap = new Dictionary<string, CompiledParameterSpec>(msg.Parameters.Length, StringComparer.Ordinal);
      var paramArr = msg.Parameters.Array;

      for (var i = 0; i < paramArr.Length; i++)
      {
         paramMap[paramArr[i].Name] = paramArr[i];
      }

      writer.WriteLine("switch (locale)");
      writer.OpenBody();

      var trans = msg.Translations.Array;

      for (var t = 0; t < trans.Length; t++)
      {
         if (trans[t].LocaleIndex == _spec.DefaultLocaleIndex)
         {
            continue;
         }

         var loc = locales[trans[t].LocaleIndex];
         writer.WriteLineInterpolated($"case Locale.{loc.EnumMemberName}:");
         writer.OpenBody();
         EmitNodes(ref writer, trans[t].Nodes, loc, paramMap, isUtf8, activePluralVar: null, activePluralType: PlaceholderParameterType.Int32);
         writer.WriteLine("return;");
         writer.CloseBody();
      }

      var defaultLoc = locales[_spec.DefaultLocaleIndex];
      writer.WriteLine("default:");
      writer.OpenBody();
      EmitNodes(ref writer, trans[_spec.DefaultLocaleIndex].Nodes, defaultLoc, paramMap, isUtf8, activePluralVar: null, activePluralType: PlaceholderParameterType.Int32);
      writer.WriteLine("return;");
      writer.CloseBody();

      writer.CloseBody();
   }

   private void EmitNodes(
      ref CodeTextWriter writer,
      SequenceArray<MessageNodeSpec> nodes,
      CompiledLocaleSpec locale,
      Dictionary<string, CompiledParameterSpec> paramMap,
      bool isUtf8,
      string? activePluralVar,
      PlaceholderParameterType activePluralType)
   {
      var arr = nodes.Array;

      for (var i = 0; i < arr.Length; i++)
      {
         var node = arr[i];

         switch (node.Kind)
         {
            case MessageNodeKind.Literal:
               EmitLiteralWrite(ref writer, node.Text, isUtf8);
               break;

            case MessageNodeKind.Placeholder:
               if (paramMap.TryGetValue(node.Text, out var paramSpec))
               {
                  EmitPlaceholderWrite(ref writer, paramSpec, node.Format, locale, isUtf8);
               }

               break;

            case MessageNodeKind.PluralHash:
               if (activePluralVar is not null)
               {
                  EmitPluralHashWrite(ref writer, activePluralVar, activePluralType, locale, isUtf8);
               }
               else
               {
                  EmitLiteralWrite(ref writer, "#", isUtf8);
               }

               break;

            case MessageNodeKind.Plural:
            case MessageNodeKind.SelectOrdinal:
               if (paramMap.TryGetValue(node.Text, out var pluralParam))
               {
                  EmitPluralBlock(ref writer, node, pluralParam, locale, paramMap, isUtf8);
               }

               break;

            case MessageNodeKind.Select:
               if (paramMap.TryGetValue(node.Text, out var selectParam))
               {
                  EmitSelectBlock(ref writer, node, selectParam, locale, paramMap, isUtf8, activePluralVar, activePluralType);
               }

               break;
         }
      }
   }

   private void EmitLiteralWrite(ref CodeTextWriter writer, string text, bool isUtf8)
   {
      if (text.Length == 0)
      {
         return;
      }

      if (isUtf8)
      {
         writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteLiteralUtf8(writer, {EscapeCSharpString(text)}u8);");
      }
      else
      {
         writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteLiteral(writer, {EscapeCSharpString(text)});");
      }
   }

   private void EmitPlaceholderWrite(
      ref CodeTextWriter writer,
      CompiledParameterSpec param,
      string? format,
      CompiledLocaleSpec locale,
      bool isUtf8)
   {
      var fmtArg = string.IsNullOrEmpty(format)
         ? "global::System.ReadOnlySpan<char>.Empty"
         : $"global::System.MemoryExtensions.AsSpan({EscapeCSharpString(format!)})";

      var cultureExpr = $"global::Beskar.Localization.Formatting.LocalizationCultureCache.Get({EscapeCSharpString(locale.CanonicalTag)})";

      if (param.ParamType == PlaceholderParameterType.String)
      {
         if (isUtf8)
         {
            writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteTextUtf8(writer, {param.CSharpParamName}, escapeMode);");
         }
         else
         {
            writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteText(writer, {param.CSharpParamName}, escapeMode);");
         }

         return;
      }

      if (param.ParamType == PlaceholderParameterType.Boolean)
      {
         if (isUtf8)
         {
            writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteBooleanUtf8(writer, {param.CSharpParamName}, escapeMode);");
         }
         else
         {
            writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteBoolean(writer, {param.CSharpParamName}, escapeMode);");
         }

         return;
      }

      if (isUtf8)
      {
         writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteFormattableUtf8(writer, {param.CSharpParamName}, {fmtArg}, {cultureExpr}, escapeMode);");
      }
      else
      {
         writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteFormattable(writer, {param.CSharpParamName}, {fmtArg}, {cultureExpr}, escapeMode);");
      }
   }

   private void EmitPluralHashWrite(
      ref CodeTextWriter writer,
      string pluralVar,
      PlaceholderParameterType paramType,
      CompiledLocaleSpec locale,
      bool isUtf8)
   {
      var cultureExpr = $"global::Beskar.Localization.Formatting.LocalizationCultureCache.Get({EscapeCSharpString(locale.CanonicalTag)})";
      var fmt = paramType is PlaceholderParameterType.Int32 or PlaceholderParameterType.Int64 ? "\"N0\"" : "\"G\"";

      if (isUtf8)
      {
         writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteFormattableUtf8(writer, {pluralVar}, {fmt}, {cultureExpr}, escapeMode);");
      }
      else
      {
         writer.WriteLineInterpolated($"global::Beskar.Localization.Formatting.LocalizationBufferWriter.WriteFormattable(writer, {pluralVar}, {fmt}, {cultureExpr}, escapeMode);");
      }
   }

   private void EmitPluralBlock(
      ref CodeTextWriter writer,
      MessageNodeSpec node,
      CompiledParameterSpec param,
      CompiledLocaleSpec locale,
      Dictionary<string, CompiledParameterSpec> paramMap,
      bool isUtf8)
   {
      var branches = node.Branches.Array;
      var exactBranches = new List<MessageBranchSpec>();
      var categoryBranches = new List<MessageBranchSpec>();
      MessageBranchSpec? otherBranch = null;

      for (var i = 0; i < branches.Length; i++)
      {
         if (branches[i].IsExactNumeric)
         {
            exactBranches.Add(branches[i]);
         }
         else if (branches[i].Selector == "other")
         {
            otherBranch = branches[i];
         }
         else
         {
            categoryBranches.Add(branches[i]);
         }
      }

      var adjVar = $"__adj{_tempVarCounter++}";

      if (node.PluralOffset > 0)
      {
         var suffix = param.ParamType == PlaceholderParameterType.Decimal ? "m" : string.Empty;
         writer.WriteLineInterpolated($"var {adjVar} = {param.CSharpParamName} - {node.PluralOffset}{suffix};");
      }
      else
      {
         writer.WriteLineInterpolated($"var {adjVar} = {param.CSharpParamName};");
      }

      var hasExactIf = false;

      for (var i = 0; i < exactBranches.Count; i++)
      {
         var eb = exactBranches[i];
         var keyword = i == 0 ? "if" : "else if";
         var exactLit = param.ParamType == PlaceholderParameterType.Decimal
            ? $"{eb.ExactNumericValue}m"
            : eb.ExactNumericValue.ToString(CultureInfo.InvariantCulture);

         writer.WriteLineInterpolated($"{keyword} ({param.CSharpParamName} == {exactLit})");
         writer.OpenBody();
         EmitNodes(ref writer, eb.Children, locale, paramMap, isUtf8, adjVar, param.ParamType);
         writer.CloseBody();
         hasExactIf = true;
      }

      if (hasExactIf)
      {
         writer.WriteLine("else");
         writer.OpenBody();
      }

      var selectorMethod = node.Kind == MessageNodeKind.SelectOrdinal ? "SelectOrdinal" : "SelectCardinal";
      var localeArg = locale.IsPseudo ? _spec.Locales.Array[_spec.DefaultLocaleIndex].NormalizedTag : locale.NormalizedTag;
      var selectExpr = $"global::Beskar.Localization.Plurals.CldrPluralRules.{selectorMethod}({EscapeCSharpString(localeArg)}, {adjVar})";

      if (categoryBranches.Count == 0 && otherBranch is not null)
      {
         EmitNodes(ref writer, otherBranch.Value.Children, locale, paramMap, isUtf8, adjVar, param.ParamType);
      }
      else
      {
         writer.WriteLineInterpolated($"switch ({selectExpr})");
         writer.OpenBody();

         for (var i = 0; i < categoryBranches.Count; i++)
         {
            var cb = categoryBranches[i];
            var enumVal = MapPluralSelectorToEnumName(cb.Selector);
            writer.WriteLineInterpolated($"case global::Beskar.Localization.Contracts.Enums.PluralCategory.{enumVal}:");
            writer.OpenBody();
            EmitNodes(ref writer, cb.Children, locale, paramMap, isUtf8, adjVar, param.ParamType);
            writer.WriteLine("break;");
            writer.CloseBody();
         }

         writer.WriteLine("default:");
         writer.OpenBody();

         if (otherBranch is not null)
         {
            EmitNodes(ref writer, otherBranch.Value.Children, locale, paramMap, isUtf8, adjVar, param.ParamType);
         }

         writer.WriteLine("break;");
         writer.CloseBody();
         writer.CloseBody();
      }

      if (hasExactIf)
      {
         writer.CloseBody();
      }
   }

   private void EmitSelectBlock(
      ref CodeTextWriter writer,
      MessageNodeSpec node,
      CompiledParameterSpec param,
      CompiledLocaleSpec locale,
      Dictionary<string, CompiledParameterSpec> paramMap,
      bool isUtf8,
      string? activePluralVar,
      PlaceholderParameterType activePluralType)
   {
      var branches = node.Branches.Array;
      MessageBranchSpec? otherBranch = null;
      var wroteFirst = false;

      for (var i = 0; i < branches.Length; i++)
      {
         var br = branches[i];

         if (br.Selector.Equals("other", StringComparison.OrdinalIgnoreCase))
         {
            otherBranch = br;
            continue;
         }

         var kw = wroteFirst ? "else if" : "if";
         writer.WriteLineInterpolated($"{kw} (global::System.MemoryExtensions.Equals({param.CSharpParamName}, {EscapeCSharpString(br.Selector)}, global::System.StringComparison.OrdinalIgnoreCase))");
         writer.OpenBody();
         EmitNodes(ref writer, br.Children, locale, paramMap, isUtf8, activePluralVar, activePluralType);
         writer.CloseBody();
         wroteFirst = true;
      }

      if (otherBranch is not null)
      {
         if (wroteFirst)
         {
            writer.WriteLine("else");
            writer.OpenBody();
            EmitNodes(ref writer, otherBranch.Value.Children, locale, paramMap, isUtf8, activePluralVar, activePluralType);
            writer.CloseBody();
         }
         else
         {
            EmitNodes(ref writer, otherBranch.Value.Children, locale, paramMap, isUtf8, activePluralVar, activePluralType);
         }
      }
   }

   private void WriteBoundAndGroupStructs(ref CodeTextWriter writer)
   {
      var messages = _spec.Messages.Array;
      var rootGroups = _spec.RootGroups.Array;
      var rootMessageIndices = _spec.RootMessageIndices.Array;
      var emitUtf8 = _spec.Declaration.EmitUtf8Methods;

      writer.WriteLine("/// <summary>Zero-allocation locale-bound fluent accessor for this catalog.</summary>");
      writer.WriteLine("public readonly struct Bound(Locale locale)");
      writer.OpenBody();
      writer.WriteLine("/// <summary>Gets the bound compiled <see cref=\"Locale\"/>.</summary>");
      writer.WriteLine("public Locale Locale { get; } = locale;");
      writer.WriteLine();
      writer.WriteLine("/// <summary>Gets the canonical <see cref=\"global::Beskar.Localization.Contracts.Models.LocaleTag\"/>.</summary>");
      writer.WriteLine("public global::Beskar.Localization.Contracts.Models.LocaleTag Tag => GetLocaleTag(Locale);");
      writer.WriteLine();
      writer.WriteLine("/// <summary>Gets the writing direction (<see cref=\"global::Beskar.Localization.Contracts.Enums.TextDirection\"/>).</summary>");
      writer.WriteLine("public global::Beskar.Localization.Contracts.Enums.TextDirection Direction => GetDirection(Locale);");
      writer.WriteLine();
      writer.WriteLine("/// <summary>Gets the cached read-only <see cref=\"global::System.Globalization.CultureInfo\"/>.</summary>");
      writer.WriteLine("public global::System.Globalization.CultureInfo Culture => GetCulture(Locale);");

      for (var i = 0; i < rootGroups.Length; i++)
      {
         var g = rootGroups[i];
         writer.WriteLine();
         writer.WriteLineInterpolated($"/// <summary>Accesses messages under group <c>{EscapeXml(g.Name)}</c>.</summary>");
         writer.WriteLineInterpolated($"public {g.StructName} {g.Name} => new(Locale);");
      }

      for (var i = 0; i < rootMessageIndices.Length; i++)
      {
         WriteGroupMessageForwarders(ref writer, _spec.Declaration.TypeName, messages[rootMessageIndices[i]], emitUtf8);
      }

      writer.CloseBody();
      writer.WriteLine();

      for (var i = 0; i < rootGroups.Length; i++)
      {
         WriteGroupStructRecursive(ref writer, rootGroups[i], messages, emitUtf8);
      }
   }

   private void WriteGroupStructRecursive(
      ref CodeTextWriter writer,
      CompiledGroupSpec group,
      CompiledMessageSpec[] messages,
      bool emitUtf8)
   {
      writer.WriteLineInterpolated($"/// <summary>Zero-allocation fluent group accessor for <c>{EscapeXml(group.Name)}</c>.</summary>");
      writer.WriteLineInterpolated($"public readonly struct {group.StructName}(Locale locale)");
      writer.OpenBody();
      writer.WriteLine("private readonly Locale _locale = locale;");

      var childGroups = group.ChildGroups.Array;

      for (var i = 0; i < childGroups.Length; i++)
      {
         var cg = childGroups[i];
         writer.WriteLine();
         writer.WriteLineInterpolated($"/// <summary>Accesses messages under subgroup <c>{EscapeXml(cg.Name)}</c>.</summary>");
         writer.WriteLineInterpolated($"public {cg.StructName} {cg.Name} => new(_locale);");
      }

      var msgIndices = group.MessageIndices.Array;

      for (var i = 0; i < msgIndices.Length; i++)
      {
         WriteGroupMessageForwarders(ref writer, _spec.Declaration.TypeName, messages[msgIndices[i]], emitUtf8, localeField: "_locale");
      }

      writer.CloseBody();
      writer.WriteLine();

      for (var i = 0; i < childGroups.Length; i++)
      {
         WriteGroupStructRecursive(ref writer, childGroups[i], messages, emitUtf8);
      }
   }

   private static void WriteGroupMessageForwarders(
      ref CodeTextWriter writer,
      string catalogTypeName,
      CompiledMessageSpec msg,
      bool emitUtf8,
      string localeField = "Locale")
   {
      var sigNoLeading = BuildParameterSignature(msg.Parameters, leadingComma: false);
      var sigWithLeading = BuildParameterSignature(msg.Parameters, leadingComma: true);
      var passWithLeading = BuildParameterPassList(msg.Parameters, leadingComma: true);
      var docSummary = BuildMethodSummary(msg);

      writer.WriteLine();
      writer.WriteLineInterpolated($"/// <summary>Formats {docSummary}.</summary>");
      writer.WriteLineInterpolated($"public string {msg.LeafMethodName}({sigNoLeading})");
      writer.WriteLineInterpolated($"   => {catalogTypeName}.Format{msg.FlatMethodName}({localeField}{passWithLeading});");

      writer.WriteLine();
      writer.WriteLineInterpolated($"/// <summary>Writes {docSummary} directly into <paramref name=\"writer\"/> without heap allocation.</summary>");
      writer.WriteLineInterpolated($"public void Write{msg.LeafMethodName}(global::System.Buffers.IBufferWriter<char> writer{sigWithLeading}, global::Beskar.Localization.Contracts.Enums.TextEscapeMode escapeMode = global::Beskar.Localization.Contracts.Enums.TextEscapeMode.None)");
      writer.WriteLineInterpolated($"   => {catalogTypeName}.Write{msg.FlatMethodName}(writer, {localeField}{passWithLeading}, escapeMode);");

      if (emitUtf8)
      {
         writer.WriteLine();
         writer.WriteLineInterpolated($"/// <summary>Writes {docSummary} directly as UTF-8 bytes into <paramref name=\"writer\"/> without heap allocation.</summary>");
         writer.WriteLineInterpolated($"public void Write{msg.LeafMethodName}Utf8(global::System.Buffers.IBufferWriter<byte> writer{sigWithLeading}, global::Beskar.Localization.Contracts.Enums.TextEscapeMode escapeMode = global::Beskar.Localization.Contracts.Enums.TextEscapeMode.None)");
         writer.WriteLineInterpolated($"   => {catalogTypeName}.Write{msg.FlatMethodName}Utf8(writer, {localeField}{passWithLeading}, escapeMode);");
      }
   }

   private void WriteCatalogInterfaceImplementation(ref CodeTextWriter writer)
   {
      var decl = _spec.Declaration;
      var locales = _spec.Locales.Array;
      var messages = _spec.Messages.Array;

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLineInterpolated($"public string CatalogName => {EscapeCSharpString(decl.BaseName)};");
      writer.WriteLine();
      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLineInterpolated($"public global::Beskar.Localization.Contracts.Models.LocaleTag DefaultLocale => s_supportedLocales[{_spec.DefaultLocaleIndex}];");
      writer.WriteLine();
      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public global::System.Collections.Generic.IReadOnlyList<global::Beskar.Localization.Contracts.Models.LocaleTag> SupportedLocales => s_supportedLocales;");
      writer.WriteLine();
      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public global::System.Collections.Generic.IReadOnlyList<global::Beskar.Localization.Contracts.Models.LocaleDescriptor> LocaleDescriptors => s_localeDescriptors;");
      writer.WriteLine();
      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public global::System.Collections.Generic.IReadOnlyList<global::Beskar.Localization.Contracts.Models.CatalogKeyDescriptor> KeyDescriptors => s_keyDescriptors;");
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public bool ContainsLocale(global::System.ReadOnlySpan<char> locale)");
      writer.OpenBody();
      writer.WriteLine("global::System.Span<char> buf = stackalloc char[global::Beskar.Localization.Contracts.Models.LocaleTag.MaxLength];");
      writer.WriteLine();
      writer.WriteLine("if (locale.Length > buf.Length || !global::Beskar.Localization.Negotiation.LocaleTagNormalizer.TryNormalize(locale, buf, out var len))");
      writer.OpenBody();
      writer.WriteLine("return false;");
      writer.CloseBody();
      writer.WriteLine();
      writer.WriteLine("var norm = buf[..len];");
      writer.WriteLine();
      writer.WriteLine("for (var i = 0; i < s_supportedLocales.Length; i++)");
      writer.OpenBody();
      writer.WriteLine("if (global::System.MemoryExtensions.Equals(global::System.MemoryExtensions.AsSpan(s_supportedLocales[i].Normalized), norm, global::System.StringComparison.Ordinal))");
      writer.OpenBody();
      writer.WriteLine("return true;");
      writer.CloseBody();
      writer.CloseBody();
      writer.WriteLine();
      writer.WriteLine("return false;");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public bool ContainsKey(global::System.ReadOnlySpan<char> key)");
      writer.OpenBody();
      writer.WriteLine("return key switch");
      writer.OpenBody();

      for (var i = 0; i < messages.Length; i++)
      {
         writer.WriteLineInterpolated($"{EscapeCSharpString(messages[i].Key)} => true,");
      }

      writer.WriteLine("_ => false");
      writer.CloseBodySemicolon();
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("global::Beskar.Localization.Contracts.Models.LocaleTag global::Beskar.Localization.Contracts.Interfaces.ILocalizationCatalog.ResolveLocale(global::System.ReadOnlySpan<char> requestedLocale)");
      writer.WriteLine("   => GetLocaleTag(ResolveLocale(requestedLocale));");
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("global::Beskar.Localization.Contracts.Models.LocaleTag global::Beskar.Localization.Contracts.Interfaces.ILocalizationCatalog.NegotiateAcceptLanguage(global::System.ReadOnlySpan<char> acceptLanguageHeader)");
      writer.WriteLine("   => GetLocaleTag(NegotiateAcceptLanguage(acceptLanguageHeader));");
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("global::Beskar.Localization.Contracts.Models.LocaleTag global::Beskar.Localization.Contracts.Interfaces.ILocalizationCatalog.NegotiateAcceptLanguage(global::System.ReadOnlySpan<byte> acceptLanguageHeaderUtf8)");
      writer.WriteLine("   => GetLocaleTag(NegotiateAcceptLanguage(acceptLanguageHeaderUtf8));");
      writer.WriteLine();

      var hasParameterless = false;

      for (var i = 0; i < messages.Length; i++)
      {
         if (messages[i].Parameters.Length == 0)
         {
            hasParameterless = true;
            break;
         }
      }

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public bool TryFormat(global::System.ReadOnlySpan<char> locale, global::System.ReadOnlySpan<char> key, global::System.Buffers.IBufferWriter<char> writer)");
      writer.OpenBody();
      writer.WriteLine("global::System.ArgumentNullException.ThrowIfNull(writer);");

      if (hasParameterless)
      {
         writer.WriteLine("var resolved = ResolveLocale(locale);");
         writer.WriteLine();
         writer.WriteLine("switch (key)");
         writer.OpenBody();

         for (var i = 0; i < messages.Length; i++)
         {
            var msg = messages[i];

            if (msg.Parameters.Length == 0)
            {
               writer.WriteLineInterpolated($"case {EscapeCSharpString(msg.Key)}:");
               writer.OpenBody();
               writer.WriteLineInterpolated($"Write{msg.FlatMethodName}(writer, resolved);");
               writer.WriteLine("return true;");
               writer.CloseBody();
            }
         }

         writer.CloseBody();
         writer.WriteLine();
      }

      writer.WriteLine("return TryFormat(locale, key, [], writer);");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public bool TryFormatUtf8(global::System.ReadOnlySpan<char> locale, global::System.ReadOnlySpan<char> key, global::System.Buffers.IBufferWriter<byte> writer)");
      writer.OpenBody();
      writer.WriteLine("global::System.ArgumentNullException.ThrowIfNull(writer);");

      if (decl.EmitUtf8Methods && hasParameterless)
      {
         writer.WriteLine("var resolved = ResolveLocale(locale);");
         writer.WriteLine();
         writer.WriteLine("switch (key)");
         writer.OpenBody();

         for (var i = 0; i < messages.Length; i++)
         {
            var msg = messages[i];

            if (msg.Parameters.Length == 0)
            {
               writer.WriteLineInterpolated($"case {EscapeCSharpString(msg.Key)}:");
               writer.OpenBody();
               writer.WriteLineInterpolated($"Write{msg.FlatMethodName}Utf8(writer, resolved);");
               writer.WriteLine("return true;");
               writer.CloseBody();
            }
         }

         writer.CloseBody();
         writer.WriteLine();
      }

      writer.WriteLine("return TryFormatUtf8(locale, key, [], writer);");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public bool TryFormat(global::System.ReadOnlySpan<char> locale, global::System.ReadOnlySpan<char> key, global::System.ReadOnlySpan<global::Beskar.Localization.Contracts.Models.LocalizationArgument> arguments, global::System.Buffers.IBufferWriter<char> writer)");
      writer.OpenBody();
      writer.WriteLine("global::System.ArgumentNullException.ThrowIfNull(writer);");
      writer.WriteLine("var resolved = ResolveLocale(locale);");
      writer.WriteLine();
      writer.WriteLine("if (!TryGetRawTemplate(resolved, key, out var template))");
      writer.OpenBody();
      writer.WriteLine("return false;");
      writer.CloseBody();
      writer.WriteLine();
      writer.WriteLine("var tag = GetLocaleTag(resolved);");
      writer.WriteLine("global::Beskar.Localization.Formatting.RuntimeMessageFormatter.Format(global::System.MemoryExtensions.AsSpan(template), global::System.MemoryExtensions.AsSpan(tag.Canonical), arguments, writer);");
      writer.WriteLine("return true;");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public bool TryFormatUtf8(global::System.ReadOnlySpan<char> locale, global::System.ReadOnlySpan<char> key, global::System.ReadOnlySpan<global::Beskar.Localization.Contracts.Models.LocalizationArgument> arguments, global::System.Buffers.IBufferWriter<byte> writer)");
      writer.OpenBody();
      writer.WriteLine("global::System.ArgumentNullException.ThrowIfNull(writer);");
      writer.WriteLine("var resolved = ResolveLocale(locale);");
      writer.WriteLine();
      writer.WriteLine("if (!TryGetRawTemplate(resolved, key, out var template))");
      writer.OpenBody();
      writer.WriteLine("return false;");
      writer.CloseBody();
      writer.WriteLine();
      writer.WriteLine("var tag = GetLocaleTag(resolved);");
      writer.WriteLine("global::Beskar.Localization.Formatting.RuntimeMessageFormatter.FormatUtf8(global::System.MemoryExtensions.AsSpan(template), global::System.MemoryExtensions.AsSpan(tag.Canonical), arguments, writer);");
      writer.WriteLine("return true;");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public bool TryGetRawTemplate(global::System.ReadOnlySpan<char> locale, global::System.ReadOnlySpan<char> key, [global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? template)");
      writer.WriteLine("   => TryGetRawTemplate(ResolveLocale(locale), key, out template);");
      writer.WriteLine();

      writer.WriteLine("private static bool TryGetRawTemplate(Locale resolved, global::System.ReadOnlySpan<char> key, [global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? template)");
      writer.OpenBody();
      writer.WriteLine("template = key switch");
      writer.OpenBody();

      for (var i = 0; i < messages.Length; i++)
      {
         var msg = messages[i];
         var trans = msg.Translations.Array;
         writer.WriteLineInterpolated($"{EscapeCSharpString(msg.Key)} => resolved switch");
         writer.OpenBody();

         for (var t = 0; t < trans.Length; t++)
         {
            if (trans[t].LocaleIndex == _spec.DefaultLocaleIndex)
            {
               continue;
            }

            var loc = locales[trans[t].LocaleIndex];
            writer.WriteLineInterpolated($"Locale.{loc.EnumMemberName} => {EscapeCSharpString(trans[t].RawTemplate)},");
         }

         writer.WriteLineInterpolated($"_ => {EscapeCSharpString(trans[_spec.DefaultLocaleIndex].RawTemplate)}");
         writer.DownIndent();
         writer.WriteLine("},");
      }

      writer.WriteLine("_ => null");
      writer.CloseBodySemicolon();
      writer.WriteLine();
      writer.WriteLine("return template is not null;");
      writer.CloseBody();
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public string GetString(global::System.ReadOnlySpan<char> locale, global::System.ReadOnlySpan<char> key)");
      writer.WriteLine("   => TryGetRawTemplate(locale, key, out var template) ? template : key.ToString();");
      writer.WriteLine();

      writer.WriteLine("/// <inheritdoc />");
      writer.WriteLine("public global::Beskar.Localization.Contracts.Models.CatalogCoverageReport GetCoverageReport()");
      writer.OpenBody();
      writer.WriteLine("var missing = new global::System.Collections.Generic.Dictionary<global::Beskar.Localization.Contracts.Models.LocaleTag, global::System.Collections.Generic.IReadOnlyList<string>>();");

      for (var i = 0; i < locales.Length; i++)
      {
         var loc = locales[i];
         var miss = loc.MissingKeys.Array;

         if (miss.Length == 0)
         {
            continue;
         }

         var sb = new StringBuilder();
         sb.Append('[');

         for (var m = 0; m < miss.Length; m++)
         {
            if (m > 0)
            {
               sb.Append(", ");
            }

            sb.Append(EscapeCSharpString(miss[m]));
         }

         sb.Append(']');
         writer.WriteLineInterpolated($"missing[s_supportedLocales[{loc.Index}]] = {sb.ToString()};");
      }

      writer.WriteLine();
      writer.WriteLineInterpolated($"return new global::Beskar.Localization.Contracts.Models.CatalogCoverageReport(CatalogName, DefaultLocale, {messages.Length}, s_localeDescriptors, missing);");
      writer.CloseBody();
   }

   private static string BuildParameterSignature(SequenceArray<CompiledParameterSpec> parameters, bool leadingComma)
   {
      var arr = parameters.Array;

      if (arr.Length == 0)
      {
         return string.Empty;
      }

      var sb = new StringBuilder();

      for (var i = 0; i < arr.Length; i++)
      {
         if (i > 0 || leadingComma)
         {
            sb.Append(", ");
         }

         sb.Append(GetCSharpParameterType(arr[i].ParamType));
         sb.Append(' ');
         sb.Append(arr[i].CSharpParamName);
      }

      return sb.ToString();
   }

   private static string BuildParameterPassList(SequenceArray<CompiledParameterSpec> parameters, bool leadingComma)
   {
      var arr = parameters.Array;

      if (arr.Length == 0)
      {
         return string.Empty;
      }

      var sb = new StringBuilder();

      for (var i = 0; i < arr.Length; i++)
      {
         if (i > 0 || leadingComma)
         {
            sb.Append(", ");
         }

         sb.Append(arr[i].CSharpParamName);
      }

      return sb.ToString();
   }

   private static string GetCSharpParameterType(PlaceholderParameterType type)
      => type switch
      {
         PlaceholderParameterType.Int32 => "int",
         PlaceholderParameterType.Int64 => "long",
         PlaceholderParameterType.Double => "double",
         PlaceholderParameterType.Decimal => "decimal",
         PlaceholderParameterType.DateTime => "global::System.DateTime",
         PlaceholderParameterType.DateTimeOffset => "global::System.DateTimeOffset",
         PlaceholderParameterType.DateOnly => "global::System.DateOnly",
         PlaceholderParameterType.TimeOnly => "global::System.TimeOnly",
         PlaceholderParameterType.Guid => "global::System.Guid",
         PlaceholderParameterType.Boolean => "bool",
         _ => "global::System.ReadOnlySpan<char>"
      };

   private static string MapPlaceholderDescriptorKind(CompiledParameterSpec param)
   {
      if (param.IsUsedInPlural)
      {
         return "Plural";
      }

      if (param.IsUsedInSelect)
      {
         return "Select";
      }

      return param.ParamType switch
      {
         PlaceholderParameterType.Int32 => "Int32",
         PlaceholderParameterType.Int64 => "Int64",
         PlaceholderParameterType.Double => "Double",
         PlaceholderParameterType.Decimal => "Decimal",
         PlaceholderParameterType.DateTime => "DateTime",
         PlaceholderParameterType.DateTimeOffset => "DateTimeOffset",
         PlaceholderParameterType.DateOnly => "DateOnly",
         PlaceholderParameterType.TimeOnly => "TimeOnly",
         PlaceholderParameterType.Guid => "Guid",
         PlaceholderParameterType.Boolean => "Boolean",
         _ => "String"
      };
   }

   private static string MapPluralSelectorToEnumName(string selector)
      => selector switch
      {
         "zero" => "Zero",
         "one" => "One",
         "two" => "Two",
         "few" => "Few",
         "many" => "Many",
         _ => "Other"
      };

   private static bool IsPureStaticLiteralMessage(CompiledMessageSpec msg)
   {
      if (msg.Parameters.Length > 0 || msg.HasPlural || msg.HasSelect)
      {
         return false;
      }

      var trans = msg.Translations.Array;

      for (var t = 0; t < trans.Length; t++)
      {
         var nodes = trans[t].Nodes.Array;

         for (var n = 0; n < nodes.Length; n++)
         {
            if (nodes[n].Kind != MessageNodeKind.Literal)
            {
               return false;
            }
         }
      }

      return true;
   }

   private static string ExtractPureLiteralText(SequenceArray<MessageNodeSpec> nodes)
   {
      var arr = nodes.Array;

      if (arr.Length == 0)
      {
         return string.Empty;
      }

      if (arr.Length == 1)
      {
         return arr[0].Text;
      }

      var sb = new StringBuilder();

      for (var i = 0; i < arr.Length; i++)
      {
         sb.Append(arr[i].Text);
      }

      return sb.ToString();
   }

   private static string BuildMethodSummary(CompiledMessageSpec msg)
   {
      if (!string.IsNullOrWhiteSpace(msg.Description))
      {
         return $"<c>{EscapeXml(msg.Key)}</c> - {EscapeXml(msg.Description!)}";
      }

      return $"localized message <c>{EscapeXml(msg.Key)}</c>";
   }

   private static string EscapeXml(string value)
   {
      if (value.IndexOfAny(XmlEscapeChars) < 0)
      {
         return value;
      }

      return value
         .Replace("&", "&amp;")
         .Replace("<", "&lt;")
         .Replace(">", "&gt;")
         .Replace("\r", " ")
         .Replace("\n", " ");
   }

   private string EscapeCSharpString(string value)
   {
      var sb = _scratch;
      sb.Clear();
      sb.Append('"');

      for (var i = 0; i < value.Length; i++)
      {
         var ch = value[i];

         switch (ch)
         {
            case '"':
               sb.Append("\\\"");
               break;

            case '\\':
               sb.Append("\\\\");
               break;

            case '\r':
               sb.Append("\\r");
               break;

            case '\n':
               sb.Append("\\n");
               break;

            case '\t':
               sb.Append("\\t");
               break;

            case '\0':
               sb.Append("\\0");
               break;

            default:
               if (ch < 0x20 || ch is '\u2028' or '\u2029')
               {
                  sb.Append("\\u");
                  sb.Append(((int)ch).ToString("X4", CultureInfo.InvariantCulture));
               }
               else
               {
                  sb.Append(ch);
               }

               break;
         }
      }

      sb.Append('"');
      return sb.ToString();
   }
}
