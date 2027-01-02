// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Globalization;
using System.Runtime.CompilerServices;
using Xunit;

// The units, the equation parameters and the messages of the file readers are static, so no two tests run at once
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace PrePoMax.Tests
{
    internal static class AssemblySetup
    {
        // Methods                                                                                                                  
        // The culture PrePoMax sets at its start
        [ModuleInitializer]
        internal static void SetCulture()
        {
            CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NumberGroupSeparator = "";
            //
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
    }
}
