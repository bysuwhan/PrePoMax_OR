// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Reflection;
using System.Runtime.Serialization;
using Xunit;

namespace PrePoMax.Tests
{
    // Files of versions before the .pmx container are read through the constructors with a SerializationInfo. A type that
    // loses its constructor is read by its field names without any error, so a refactoring must not lower the counts
    public class LegacyConstructorTests
    {
        // Methods                                                                                                                  
        [Theory]
        [InlineData(typeof(CaeGlobals.UnitSystem), 8)]
        [InlineData(typeof(CaeMesh.FeMesh), 29)]
        [InlineData(typeof(CaeModel.FeModel), 99)]
        [InlineData(typeof(CaeResults.FeResults), 7)]
        [InlineData(typeof(CaeJob.AnalysisJob), 1)]
        public void TypesReadFromOldFiles_KeepTheirSerializationInfoConstructor(Type typeOfAssembly, int minimumCount)
        {
            Type[] parameters = new Type[] { typeof(SerializationInfo), typeof(StreamingContext) };
            int count = 0;
            foreach (Type type in typeOfAssembly.Assembly.GetTypes())
            {
                if (type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                                        null, parameters, null) != null) count++;
            }
            Assert.True(count >= minimumCount, typeOfAssembly.Assembly.GetName().Name + " has " + count +
                                               " types with the constructor, " + minimumCount + " are expected.");
        }
    }
}
