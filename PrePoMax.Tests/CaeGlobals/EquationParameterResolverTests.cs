// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using CaeGlobals;
using Xunit;

namespace PrePoMax.Tests
{
    public class EquationParameterResolverTests : StaticStateTest
    {
        // Methods                                                                                                                  
        [Fact]
        public void Evaluate_AnyOrder_ResolvesDependencies()
        {
            Dictionary<string, double> values;
            Dictionary<string, string> errors = Evaluate(out values, "c", "=a+b", "b", "=2*a", "a", "3");
            //
            Assert.Empty(errors);
            Assert.Equal(3, values["a"]);
            Assert.Equal(6, values["B"]);
            Assert.Equal(9, values["c"]);
            Assert.Equal(18, MyNCalc.SolveEquation("=2*c"));
        }
        [Fact]
        public void Evaluate_CircularReference_NamesTheCycle()
        {
            Dictionary<string, double> values;
            Dictionary<string, string> errors = Evaluate(out values, "a", "=b", "b", "=c+1", "c", "=a", "d", "4");
            //
            Assert.Equal("Circular reference: a -> b -> c -> a.", errors["a"]);
            Assert.Equal("Circular reference: b -> c -> a -> b.", errors["b"]);
            Assert.Equal(3, errors.Count);
            Assert.Equal(new string[] { "d" }, values.Keys);
        }
        [Fact]
        public void Evaluate_SelfReference_IsCircular()
        {
            Assert.Equal("Circular reference: a -> a.", Evaluate(out _, "a", "=a+1")["a"]);
        }
        [Fact]
        public void Evaluate_DependencyWithError_IsNamed()
        {
            Dictionary<string, string> errors = Evaluate(out _, "a", "=missing+1", "b", "=2*a");
            //
            Assert.Contains("missing", errors["a"]);
            Assert.Equal("The parameter 'a' cannot be evaluated.", errors["b"]);
        }
        [Fact]
        public void Evaluate_NotFiniteValue_IsAnError()
        {
            Dictionary<string, string> errors = Evaluate(out _, "a", "=1/0", "b", "=sqrt(-1)");
            //
            Assert.Contains("infinity", errors["a"]);
            Assert.Contains("NaN", errors["b"]);
        }
        [Fact]
        public void Evaluate_PropertyParameters_CanBeUsed()
        {
            Dictionary<string, object> properties = new Dictionary<string, object> { { "Part.Volume", 8.0 } };
            KeyValuePair<string, string>[] equations = new KeyValuePair<string, string>[]
            {
                new KeyValuePair<string, string>("half", "=Part.Volume/2")
            };
            Dictionary<string, double> values;
            //
            Assert.Empty(EquationParameterResolver.Evaluate(equations, properties, out values));
            Assert.Equal(4, values["half"]);
        }
        [Fact]
        public void Evaluate_DropsTheParametersOfThePreviousCall()
        {
            Evaluate(out _, "a", "1");
            Assert.Empty(EquationParameterResolver.Evaluate(null, null, out _));
            Assert.Empty(MyNCalc.ExistingParameters);
        }
        private static Dictionary<string, string> Evaluate(out Dictionary<string, double> values, params string[] nameEquations)
        {
            List<KeyValuePair<string, string>> pairs = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < nameEquations.Length; i += 2)
                pairs.Add(new KeyValuePair<string, string>(nameEquations[i], nameEquations[i + 1]));
            return EquationParameterResolver.Evaluate(pairs, null, out values);
        }
    }
}
