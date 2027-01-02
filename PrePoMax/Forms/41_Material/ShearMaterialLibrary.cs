using CaeGlobals;
using CaeModel;
using System;
using System.IO;
using System.Linq;

namespace PrePoMax.Forms
{
    internal static class ShearMaterialLibrary
    {
        internal static string FilePath => Path.Combine(Tools.GetStartupPath(), "PrePoMaxShear.lib");

        internal static bool IsBundled(string path) =>
            string.Equals(path, FilePath, StringComparison.OrdinalIgnoreCase);

        internal static Material Read(string name)
        {
            var library = Tools.LoadDumpFromFile<MaterialLibraryItem>(FilePath);
            return library.Items.FirstOrDefault(category => category.Name == "PrePoMaxShear")?
                          .Items.FirstOrDefault(item => item.Name == name)?.Tag;
        }
    }
}
