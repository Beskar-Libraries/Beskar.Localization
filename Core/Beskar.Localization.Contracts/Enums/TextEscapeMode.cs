using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// Output escaping strategy applied when writing interpolated values to an <c>IBufferWriter</c>.
/// </summary>
[FastEnum]
public enum TextEscapeMode : byte
{
   /// <summary>Write values directly with no escaping.</summary>
   None = 0,

   /// <summary>Escape HTML text special characters (<c>&amp;</c>, <c>&lt;</c>, <c>&gt;</c>, <c>&quot;</c>, <c>&#39;</c>).</summary>
   Html = 1,

   /// <summary>Escape HTML attribute characters including quotes and control characters.</summary>
   HtmlAttribute = 2,

   /// <summary>Escape JSON string characters per RFC 8259.</summary>
   JsonString = 3,

   /// <summary>Percent-encode URI component characters per RFC 3986.</summary>
   UrlComponent = 4
}
