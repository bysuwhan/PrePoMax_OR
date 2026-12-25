using System;
using System.IO;

namespace CaeGlobals
{
    public static class ProjectFile
    {
        public const string Extension = ".pmxor";
        public const string SaveError = "Save PrePoMax OR projects with the .pmxor extension. Original .pmx files are read-only.";

        public static bool IsWritableProject(string path) =>
            string.Equals(Path.GetExtension(path), Extension, StringComparison.OrdinalIgnoreCase);

        public static bool IsProject(string path) =>
            IsWritableProject(path) || string.Equals(Path.GetExtension(path), ".pmx", StringComparison.OrdinalIgnoreCase);

        public static string SavePath(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            if (!Path.HasExtension(path)) path = Path.ChangeExtension(path, Extension);
            if (!IsWritableProject(path)) throw new CaeException(UiText.Get(SaveError));
            return path;
        }
    }
}
