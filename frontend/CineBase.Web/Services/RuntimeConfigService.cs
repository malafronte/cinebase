using System.Text.RegularExpressions;

namespace CineBase.Web.Services;

internal static class RuntimeConfigService
{
    public static string BuildRuntimeConfigScript(string webRootPath, IConfiguration config)
    {
        var templatePath = Path.Combine(webRootPath, "js", "runtime-config.js");
        var template = File.ReadAllText(templatePath);

        return BuildRuntimeConfigScript(
            template,
            config["API_BASE_URL"],
            config["MEDIA_BASE_URL"],
            config["DEPLOYMENT_MODE"],
            config["SHOW_DISCLAIMER"]);
    }

    private static string BuildRuntimeConfigScript(string template, string? rawApiBaseUrl, string? rawMediaBaseUrl, string? rawDeploymentMode, string? rawShowDisclaimer)
    {
        var deploymentMode = NormalizeDeploymentMode(rawDeploymentMode);
        var apiBaseUrl = NormalizeBaseUrl(rawApiBaseUrl, deploymentMode == "edge-rewrite" ? "/api" : "http://localhost:5000/api");
        var mediaBaseUrl = NormalizeBaseUrl(rawMediaBaseUrl, deploymentMode == "edge-rewrite" ? "/media" : "http://localhost:5000/media");
        var defaultDirectApiBaseUrl = IsAbsoluteUrl(apiBaseUrl) ? apiBaseUrl : "http://localhost:5000/api";
        var defaultDirectMediaBaseUrl = IsAbsoluteUrl(mediaBaseUrl) ? mediaBaseUrl : "http://localhost:5000/media";
        var showDisclaimer = string.Equals(rawShowDisclaimer?.Trim(), "true", StringComparison.OrdinalIgnoreCase) ? "true" : "false";

        var output = ReplaceOrThrow(template, @"^\s*apiBaseUrl:\s*'.*',\s*$", $"  apiBaseUrl: '{EscapeJsString(apiBaseUrl)}',", "apiBaseUrl");
        output = ReplaceOrThrow(output, @"^\s*mediaBaseUrl:\s*'.*',\s*$", $"  mediaBaseUrl: '{EscapeJsString(mediaBaseUrl)}',", "mediaBaseUrl");
        output = ReplaceOrThrow(output, @"^\s*showDisclaimer:\s*'.*',\s*$", $"  showDisclaimer: '{EscapeJsString(showDisclaimer)}',", "showDisclaimer");
        output = ReplaceOrThrow(output, @"^\s*deploymentMode:\s*'.*'\s*$", $"  deploymentMode: '{EscapeJsString(deploymentMode)}'", "deploymentMode");
        output = ReplaceOrThrow(output, @"^\s*var DEFAULT_DIRECT_API_BASE_URL = '.*';\s*$", $"  var DEFAULT_DIRECT_API_BASE_URL = '{EscapeJsString(defaultDirectApiBaseUrl)}';", "defaultDirectApiBaseUrl");
        output = ReplaceOrThrow(output, @"^\s*var DEFAULT_DIRECT_MEDIA_BASE_URL = '.*';\s*$", $"  var DEFAULT_DIRECT_MEDIA_BASE_URL = '{EscapeJsString(defaultDirectMediaBaseUrl)}';", "defaultDirectMediaBaseUrl");

        return output;
    }

    private static string ReplaceOrThrow(string source, string pattern, string replacement, string label)
    {
        var regex = new Regex(pattern, RegexOptions.Multiline | RegexOptions.CultureInvariant);
        if (!regex.IsMatch(source))
        {
            throw new InvalidOperationException($"Impossibile generare runtime-config.js: placeholder '{label}' non trovato.");
        }

        return regex.Replace(source, replacement, 1);
    }

    private static string NormalizeDeploymentMode(string? value)
    {
        return string.Equals(value?.Trim(), "edge-rewrite", StringComparison.OrdinalIgnoreCase)
            ? "edge-rewrite"
            : "direct-backend";
    }

    private static string NormalizeBaseUrl(string? value, string fallback)
    {
        var resolved = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        if (resolved.Length > 1 && resolved.EndsWith('/'))
        {
            resolved = resolved[..^1];
        }

        if (!IsAbsoluteUrl(resolved) && !resolved.StartsWith('/'))
        {
            resolved = "/" + resolved;
        }

        return resolved;
    }

    private static bool IsAbsoluteUrl(string value)
    {
        return value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    private static string EscapeJsString(string value)
    {
        return value.Replace("\\", "\\\\").Replace("'", "\\'");
    }
}
