using Microsoft.AspNetCore.Hosting;

namespace SmileTrack_MVC.Helpers;

public static class PrivateUploadStorage
{
    public static string GetPrivatePath(IWebHostEnvironment environment, string relativePath)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return ResolveUnderRoot(
            Path.Combine(environment.ContentRootPath, "App_Data", "private-uploads"),
            relativePath);
    }

    public static string? ResolveStoredPath(
        IWebHostEnvironment environment,
        string? storedPath,
        string privatePrefix,
        string legacyPrefix)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (string.IsNullOrWhiteSpace(storedPath))
            return null;

        var normalizedPath = storedPath.Replace('\\', '/');
        if (TryGetFileName(normalizedPath, privatePrefix, out _))
            return ResolveUnderRoot(
                Path.Combine(environment.ContentRootPath, "App_Data", "private-uploads"),
                normalizedPath);

        if (string.IsNullOrWhiteSpace(environment.WebRootPath) ||
            !TryGetFileName(normalizedPath, legacyPrefix, out _))
        {
            return null;
        }

        return ResolveUnderRoot(environment.WebRootPath, normalizedPath);
    }

    private static bool TryGetFileName(string path, string expectedPrefix, out string fileName)
    {
        fileName = string.Empty;
        if (!path.StartsWith(expectedPrefix, StringComparison.Ordinal))
            return false;

        var suffix = path[expectedPrefix.Length..];
        if (string.IsNullOrWhiteSpace(suffix) ||
            suffix.Contains('/') ||
            suffix is "." or ".." ||
            !string.Equals(Path.GetFileName(suffix), suffix, StringComparison.Ordinal))
        {
            return false;
        }

        fileName = suffix;
        return true;
    }

    private static string ResolveUnderRoot(string root, string relativePath)
    {
        var normalizedPath = relativePath.Replace('\\', '/');
        var segments = normalizedPath.Split('/');
        if (Path.IsPathRooted(relativePath) ||
            segments.Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or ".."))
        {
            throw new ArgumentException("La ruta del archivo no es válida.", nameof(relativePath));
        }

        var fullRoot = Path.GetFullPath(root);
        var fullPath = Path.GetFullPath(Path.Combine(
            fullRoot,
            Path.Combine(segments)));
        var relativeToRoot = Path.GetRelativePath(fullRoot, fullPath);
        if (Path.IsPathRooted(relativeToRoot) ||
            relativeToRoot == ".." ||
            relativeToRoot.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
        {
            throw new ArgumentException("La ruta del archivo sale del directorio permitido.", nameof(relativePath));
        }

        return fullPath;
    }
}
