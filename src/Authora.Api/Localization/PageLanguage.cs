// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Api.Appearance;
using Authora.Api.Authentication;
using Authora.Core.Application.Localization;
using Authora.Core.Application.OAuth.Authorize;

using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace Authora.Api.Localization;

/// <summary>
///     Chooses the language of the sign-in, consent, sign-out and account pages, in this order: the <c>ui_locales</c>
///     of the current authorization or logout request, the language the signed-in User chose, the browser's
///     <c>Accept-Language</c>, and the default language (<see cref="LocalizationOptions"/>).
/// </summary>
/// <remarks>
///     Only the pages are localized: the APIs, the discovery document and the admin interface stay English, so
///     validation messages of the Admin API do not depend on the browser.
/// </remarks>
internal static class PageLanguage
{
    /// <summary>
    ///     The path of the end-session endpoint, see <c>Pages/OAuth/EndSession.cshtml</c>.
    /// </summary>
    public const string EndSessionPath = "/oauth/logout";

    /// <summary>
    ///     The name of the query or form field with the local URL a page returns to.
    /// </summary>
    public const string ReturnUrlField = "returnUrl";

    /// <summary>
    ///     Registers the localization of the pages.
    /// </summary>
    /// <param name="services">The services of the application.</param>
    /// <returns>The services, for chaining.</returns>
    public static IServiceCollection AddPageLocalization(this IServiceCollection services)
    {
        services.AddLocalization();
        services.AddOptions<RequestLocalizationOptions>().Configure<SupportedLanguages>((options, languages) =>
        {
            var cultures = languages.All.Select(CultureInfo.GetCultureInfo).ToList();

            options.DefaultRequestCulture = new RequestCulture(languages.Default);
            options.SupportedCultures = cultures;
            options.SupportedUICultures = cultures;
            options.FallBackToParentCultures = true;
            options.FallBackToParentUICultures = true;
            options.ApplyCurrentCultureToResponseHeaders = true;
            options.RequestCultureProviders =
            [
                new UiLocalesRequestCultureProvider(),
                new UserLocaleRequestCultureProvider(),
                new AcceptLanguageHeaderRequestCultureProvider()
            ];
        });

        return services;
    }

    /// <summary>
    ///     Sets the language of the pages for each request to them. Must come after the authentication, which tells the
    ///     signed-in User.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The application, for chaining.</returns>
    public static IApplicationBuilder UsePageLocalization(this IApplicationBuilder app)
    {
        return app.UseWhen(IsPage, branch => branch.UseRequestLocalization());
    }

    /// <summary>
    ///     Whether a request is for one of the localized pages.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <returns><see langword="true"/> for the pages under <c>/account</c>, the authorization and the end-session endpoint.</returns>
    public static bool IsPage(HttpContext context)
    {
        var path = context.Request.Path;

        return path.StartsWithSegments("/account", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments(SignInTargetReader.AuthorizePath, StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments(EndSessionPath, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Reads a field of the query, or of the form of a POST.
    /// </summary>
    internal static async Task<string?> ReadFieldAsync(HttpContext context, string name)
    {
        var request = context.Request;

        if (request.Query.TryGetValue(name, out var fromQuery) && !StringValues.IsNullOrEmpty(fromQuery))
        {
            return fromQuery[0];
        }

        if (!HttpMethods.IsPost(request.Method) || !request.HasFormContentType)
        {
            return null;
        }

        try
        {
            // Buffered: the page reads the same form afterwards.
            var form = await request.ReadFormAsync(context.RequestAborted);

            return form.TryGetValue(name, out var fromForm) && !StringValues.IsNullOrEmpty(fromForm) ? fromForm[0] : null;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or BadHttpRequestException)
        {
            // An oversized or broken form is rejected by the page itself; its language does not matter.
            return null;
        }
    }
}

/// <summary>
///     Takes the language from the <c>ui_locales</c> of the authorization request the page belongs to: the request
///     itself at the authorization endpoint, or the one the ReturnUrl of a sign-in page leads back to (also through
///     other pages, e.g. the second factor), including a pushed request. At the end-session endpoint, from its own
///     <c>ui_locales</c>.
/// </summary>
internal sealed class UiLocalesRequestCultureProvider : RequestCultureProvider
{
    // E.g. step-up → second factor → authorization request.
    private const int MaxNesting = 4;

    /// <inheritdoc/>
    public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var languages = httpContext.RequestServices.GetRequiredService<SupportedLanguages>();
        var requested = await GetUiLocalesAsync(httpContext);
        var match = languages.MatchFirst(requested);

        return match is null ? null : new ProviderCultureResult(match);
    }

    private static async Task<IReadOnlyList<string>> GetUiLocalesAsync(HttpContext context)
    {
        var path = context.Request.Path;

        if (path.StartsWithSegments(PageLanguage.EndSessionPath, StringComparison.OrdinalIgnoreCase))
        {
            return Split(await PageLanguage.ReadFieldAsync(context, AuthorizationRequest.UiLocalesParameter));
        }

        if (path.StartsWithSegments(SignInTargetReader.AuthorizePath, StringComparison.OrdinalIgnoreCase))
        {
            // The parameters of a GET, or of a POST: the consent form or a Client's form.
            var form = HttpMethods.IsPost(context.Request.Method) && context.Request.HasFormContentType
                ? await ReadFormAsync(context)
                : null;

            var request = AuthorizationRequest.FromParameters(name => form is not null && form.TryGetValue(name, out var values)
                ? values.ToArray()
                : context.Request.Query[name].ToArray());

            return await ReadAsync(context, request);
        }

        var returnUrl = await PageLanguage.ReadFieldAsync(context, PageLanguage.ReturnUrlField);

        for (var depth = 0; depth < MaxNesting && !string.IsNullOrEmpty(returnUrl); depth++)
        {
            var local = WithoutPathBase(context, returnUrl);
            var queryStart = local.IndexOf('?', StringComparison.Ordinal);

            // Only local URLs, like the pages themselves; anything else is not followed.
            if (queryStart < 0 || !local.StartsWith('/') || local.StartsWith("//", StringComparison.Ordinal))
            {
                break;
            }

            var query = QueryHelpers.ParseQuery(local[queryStart..]);

            if (string.Equals(local[..queryStart], SignInTargetReader.AuthorizePath, StringComparison.OrdinalIgnoreCase))
            {
                var request = AuthorizationRequest.FromParameters(name => query.TryGetValue(name, out var values) ? values.ToArray() : []);

                return await ReadAsync(context, request);
            }

            returnUrl = query.TryGetValue(PageLanguage.ReturnUrlField, out var next) ? next.FirstOrDefault() : null;
        }

        return [];
    }

    private static async Task<IReadOnlyList<string>> ReadAsync(HttpContext context, AuthorizationRequest request)
    {
        if (request.UiLocales is null && !request.IsPushedReference)
        {
            return [];
        }

        return await context.RequestServices.GetRequiredService<GetUiLocalesService>().ExecuteAsync(request, context.RequestAborted);
    }

    private static async Task<IFormCollection?> ReadFormAsync(HttpContext context)
    {
        try
        {
            return await context.Request.ReadFormAsync(context.RequestAborted);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or BadHttpRequestException)
        {
            return null;
        }
    }

    private static string WithoutPathBase(HttpContext context, string url)
    {
        var pathBase = context.Request.PathBase.Value;

        return !string.IsNullOrEmpty(pathBase) && url.StartsWith(pathBase + "/", StringComparison.OrdinalIgnoreCase)
            ? url[pathBase.Length..]
            : url;
    }

    private static string[] Split(string? languages) => languages?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
}

/// <summary>
///     Takes the language the signed-in User chose on their account page, from their Session.
/// </summary>
internal sealed class UserLocaleRequestCultureProvider : RequestCultureProvider
{
    /// <inheritdoc/>
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var locale = httpContext.User.FindFirst(SessionClaimTypes.Locale)?.Value;
        var match = httpContext.RequestServices.GetRequiredService<SupportedLanguages>().Match(locale);

        return match is null ? NullProviderCultureResult : Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(match));
    }
}
