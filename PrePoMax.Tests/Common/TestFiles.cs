// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.IO;

namespace PrePoMax.Tests
{
    internal static class TestFiles
    {
        // Methods                                                                                                                  
        public static string GetFileName(string name)
        {
            return Path.Combine(AppContext.BaseDirectory, "Files", name);
        }
    }
}
