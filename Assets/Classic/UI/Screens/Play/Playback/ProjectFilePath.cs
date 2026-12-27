using System;
using System.IO;

namespace Ked.ProjectUI
{
    // Unity Mono on Windows can stat an ordinary long path but fail to open it.
    // Extend the absolute root before appending children, including Runtime asset keys.
    public static class ProjectFilePath
    {
        public static string ForIO(string path)
        {
            if (Path.DirectorySeparatorChar != '\\' || !Path.IsPathFullyQualified(path))
                return path;

            string full = Path.GetFullPath(path);
            if (full.StartsWith(@"\\?\", StringComparison.Ordinal) ||
                full.StartsWith(@"\\.\", StringComparison.Ordinal))
                return full;
            return full.StartsWith(@"\\", StringComparison.Ordinal)
                ? @"\\?\UNC\" + full.Substring(2)
                : @"\\?\" + full;
        }
    }
}
