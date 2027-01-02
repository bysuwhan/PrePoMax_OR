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
    public sealed class TemporaryFolder : IDisposable
    {
        // Variables                                                                                                                
        private readonly DirectoryInfo _directory;


        // Constructors                                                                                                             
        public TemporaryFolder()
        {
            _directory = Directory.CreateTempSubdirectory("PrePoMax.Tests_");
        }


        // Methods                                                                                                                  
        public string GetFileName(string name)
        {
            return Path.Combine(_directory.FullName, name);
        }
        public void Dispose()
        {
            _directory.Delete(true);
        }
    }
}
