# ASP.NET Core Adapter (`Beskar.Localization.AspNetCore`)

`Beskar.Localization.AspNetCore` wires `Beskar.Localization` directly into Kestrel and ASP.NET Core minimal APIs without runtime reflection.

## Registration

```csharp
builder.Services
   .AddBeskarLocalization(opts => opts.EnablePseudoLocalization = true)
   .AddCatalog(WebMessages.Instance)
   .AddAspNetCore(opts =>
   {
      opts.QueryParameterName = "lang";
      opts.CookieName = "beskar_lang";
      opts.HeaderName = "X-Lang";
      opts.AllowPseudoLocales = builder.Environment.IsDevelopment();
      opts.ScopeIdResolver = static ctx =>
         ctx.Request.Headers.TryGetValue("X-Tenant-Id", out var tenant) ? tenant.ToString() : null;
   });

var app = builder.Build();
app.UseBeskarLocalization();
```

## Locale Precedence & Security

`LocalizationMiddleware` evaluates candidates in order and rejects any input containing control characters (`\r`, `\n`, `\0`), non-ASCII bytes, or exceeding `LocaleTag.MaxLength`:
1. Query string (`?lang=de`)
2. Cookie (`beskar_lang`)
3. Override header (`X-Lang`)
4. RFC 9110 `Accept-Language` header
5. Catalog registry `DefaultLocale`

By default, `AllowPseudoLocales` is `false` so untrusted HTTP clients cannot force pseudo-localized UI (`qps-ploc`) in production.

On every response (before headers have started), the middleware sets `Content-Language` and appends `Vary: Accept-Language` (respecting existing `Vary` header tokens including `*`).

## Reading Context in Endpoints

```csharp
app.MapGet("/api/cart/{count:int}", async (HttpContext ctx, int count) =>
{
   var locale = ctx.GetLocale();
   var bound = WebMessages.For(locale.Canonical.AsSpan());
   var buffer = new ArrayBufferWriter<byte>(128);
   bound.Cart.WriteItemsUtf8(buffer, count);

   ctx.Response.ContentType = "text/plain; charset=utf-8";
   ctx.Response.ContentLength = buffer.WrittenCount;
   await ctx.Response.BodyWriter.WriteAsync(buffer.WrittenMemory, ctx.RequestAborted);
});
```

Use `ctx.GetLocalizationContext()` (or inject `ILocalizationContextAccessor`) when you also need the active tenant `ScopeId`.

## Buffered RFC 9457 ProblemDetails

`LocalizedProblemDetailsWriter` serializes localized `application/problem+json` payloads into a pooled `ArrayBufferWriter<byte>` before writing to `HttpResponse.BodyWriter`, avoiding double-throws if the client disconnects mid-response:

```csharp
app.MapGet("/api/forbidden", (HttpContext ctx, ILocalizationFormatter formatter) =>
   LocalizedProblemDetailsWriter.WriteLocalizedProblemAsync(
      ctx,
      formatter,
      WebMessages.Keys.ProblemForbiddenTitle,
      WebMessages.Keys.ProblemForbiddenDetail,
      [LocalizationArgument.String("resource", "/api/admin/settings")],
      statusCode: StatusCodes.Status403Forbidden,
      cancellationToken: ctx.RequestAborted).AsTask());
```
