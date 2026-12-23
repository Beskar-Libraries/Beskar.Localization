using System.Buffers;
using Beskar.Localization.AspNetCore;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Example.AspNetCore;
using Beskar.Localization.Pages;

var builder = WebApplication.CreateBuilder(args);

builder.Services
   .AddBeskarLocalization(opts => opts.EnablePseudoLocalization = true)
   .AddCatalog(WebMessages.Instance)
   .UseInMemoryOverrides(overrides =>
   {
      overrides.TrySetOverride("en", WebMessages.Keys.GreetingWelcome, "Enterprise welcome, {name}!", scopeId: "tenant-acme");
   })
   .AddPagesLocalization(omitDefaultLocalePrefix: true, baseOrigin: "https://docs.beskar.dev")
   .AddAspNetCore(opts =>
   {
      opts.AllowPseudoLocales = builder.Environment.IsDevelopment();
      opts.ScopeIdResolver = static ctx => ctx.Request.Headers.TryGetValue("X-Tenant-Id", out var tenant)
         ? tenant.ToString()
         : null;
   });

var app = builder.Build();

app.UseBeskarLocalization();

app.MapGet("/", (HttpContext ctx) =>
{
   var locale = ctx.GetLocale();
   string[] endpoints =
   [
      "/api/greeting/Marvin",
      "/api/cart/3",
      "/api/orders/42?amount=129.95",
      "/api/forbidden",
      "/pages/de/docs/intro",
      "/pages/ar/docs/intro"
   ];

   return Results.Ok(new
   {
      locale = locale.Canonical,
      direction = locale.HtmlDirection,
      endpoints
   });
});

app.MapGet("/api/greeting/{name}", (HttpContext ctx, ILocalizationFormatter formatter, string name) =>
{
   var locCtx = ctx.GetLocalizationContext();
   var locale = locCtx?.Locale ?? LocaleTag.English;
   var scopeSpan = locCtx?.ScopeId is null ? [] : locCtx.ScopeId.AsSpan();
   var message = formatter.Format(
      locale.Canonical.AsSpan(),
      WebMessages.Keys.GreetingWelcome,
      [LocalizationArgument.String("name", name)],
      scopeId: scopeSpan);

   return Results.Text(message, "text/plain; charset=utf-8");
});

app.MapGet("/api/cart/{count:int}", async (HttpContext ctx, int count) =>
{
   var locale = ctx.GetLocale();
   var bound = WebMessages.For(locale.Canonical.AsSpan());
   var buffer = new ArrayBufferWriter<byte>(128);
   bound.Cart.WriteItemsUtf8(buffer, count);

   ctx.Response.ContentType = "text/plain; charset=utf-8";
   ctx.Response.ContentLength = buffer.WrittenCount;
   await ctx.Response.BodyWriter.WriteAsync(buffer.WrittenMemory, ctx.RequestAborted).ConfigureAwait(false);
});

app.MapGet("/api/orders/{id:int}", (HttpContext ctx, int id, decimal amount = 129.95m) =>
{
   var locale = ctx.GetLocale();
   var bound = WebMessages.For(locale.Canonical.AsSpan());
   return Results.Text(bound.Orders.Summary(id, amount), "text/plain; charset=utf-8");
});

app.MapGet("/api/forbidden", (HttpContext ctx, ILocalizationFormatter formatter) =>
   LocalizedProblemDetailsWriter.WriteLocalizedProblemAsync(
      ctx,
      formatter,
      WebMessages.Keys.ProblemForbiddenTitle,
      WebMessages.Keys.ProblemForbiddenDetail,
      [LocalizationArgument.String("resource", "/api/admin/settings")],
      statusCode: StatusCodes.Status403Forbidden,
      cancellationToken: ctx.RequestAborted).AsTask());

app.MapGet("/pages/{**path}", async (
   HttpContext ctx,
   LocalizedRouteResolver routeResolver,
   ILocalizationFormatter formatter,
   string? path,
   string? name) =>
{
   var pagePath = string.IsNullOrEmpty(path) ? "/" : "/" + path;
   var pageCtx = routeResolver.CreatePageContext(pagePath.AsSpan(), formatter);
   var buffer = new ArrayBufferWriter<byte>(1024);

   HtmlEscapedLocalizationWriter.WriteHtmlOpenTagUtf8(buffer, pageCtx.Locale);
   buffer.Write("\n<head>\n<meta charset=\"utf-8\" />\n"u8);
   HtmlEscapedLocalizationWriter.WriteCanonicalLinkUtf8(buffer, pageCtx.CanonicalUrl);
   HtmlEscapedLocalizationWriter.WriteAlternateLinksUtf8(buffer, pageCtx.AlternateLinks);
   buffer.Write("<title>"u8);
   pageCtx.WriteHtmlSafeUtf8(buffer, WebMessages.Keys.PagesTitle);
   buffer.Write("</title>\n</head>\n<body>\n<h1>"u8);
   pageCtx.WriteHtmlSafeUtf8(buffer, WebMessages.Keys.PagesTitle);
   buffer.Write("</h1>\n<p>"u8);
   pageCtx.WriteHtmlSafeUtf8(
      buffer,
      WebMessages.Keys.PagesSubtitle,
      [LocalizationArgument.String("name", string.IsNullOrWhiteSpace(name) ? "ASP.NET Core" : name)]);
   buffer.Write("</p>\n</body>\n</html>\n"u8);

   ctx.Response.Headers.ContentLanguage = pageCtx.HtmlLang;
   ctx.Response.ContentType = "text/html; charset=utf-8";
   ctx.Response.ContentLength = buffer.WrittenCount;
   await ctx.Response.BodyWriter.WriteAsync(buffer.WrittenMemory, ctx.RequestAborted).ConfigureAwait(false);
});

app.Run();
