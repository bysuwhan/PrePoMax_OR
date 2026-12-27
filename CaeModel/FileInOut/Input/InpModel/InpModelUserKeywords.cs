// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using System.Linq;
using CaeGlobals;
using CaeMesh;
using CaeModel;
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    // Remembers the places of the user keywords of a model, so that they are found again after new items are added to it
    internal class InpModelUserKeywords
    {
        // Variables                                                                                                                
        private readonly List<ValueTuple<CalculixUserKeyword, int[], List<object>, object>> _places;


        // Constructors                                                                                                             
        public InpModelUserKeywords(FeModel model)
        {
            _places = new List<ValueTuple<CalculixUserKeyword, int[], List<object>, object>>();
            if (model.CalculixUserKeywords == null || model.CalculixUserKeywords.Count == 0) return;
            //
            List<CalculixKeyword> keywords = GetKeywords(model);
            foreach (var entry in model.CalculixUserKeywords)
            {
                List<object> path = null;
                object previous = null;
                CalculixUserKeyword clone = entry.Value.DeepClone();
                if (keywords != null && Output.CalculixFileWriter.AddUserKeywordByIndices(keywords, entry.Key, clone))
                {
                    path = new List<object>();
                    List<CalculixKeyword> siblings = keywords;
                    foreach (int index in entry.Key.Take(entry.Key.Length - 1))
                    {
                        path.Add(GetIdentity(siblings[index]));
                        siblings = siblings[index].Keywords;
                    }
                    for (int i = entry.Key.Last() - 1; i >= 0 && previous == null; i--)
                    {
                        if (!(siblings[i] is CalculixUserKeyword)) previous = GetIdentity(siblings[i]);
                    }
                }
                _places.Add((entry.Value, entry.Key, path, previous));
            }
        }


        // Methods                                                                                                                  
        public static List<CalculixKeyword> GetKeywords(FeModel model)
        {
            try
            {
                return Output.CalculixFileWriter.GetModelKeywords(model, ConvertPyramidsToEnum.Wedges, null, true);
            }
            catch
            {
                // An item without its region cannot be written
                return null;
            }
        }
        public static HashSet<int> GetKeptElementIds(FeModel model)
        {
            HashSet<int> ids = new HashSet<int>();
            if (model.CalculixUserKeywords != null)
            {
                foreach (var entry in model.CalculixUserKeywords) AddElementIds(entry.Value.Data, ids);
            }
            return ids;
        }
        // The elements of the mesh, of the user keywords and those the writer makes from the springs, masses and other items
        public static HashSet<int> GetElementIds(FeModel model)
        {
            HashSet<int> ids = GetKeptElementIds(model);
            if (model.Mesh != null) ids.UnionWith(model.Mesh.Elements.Keys);
            Stack<CalculixKeyword> keywords = new Stack<CalculixKeyword>(GetKeywords(model) ?? new List<CalculixKeyword>());
            while (keywords.Count > 0)
            {
                CalculixKeyword keyword = keywords.Pop();
                foreach (CalculixKeyword child in keyword.Keywords) keywords.Push(child);
                if (!(keyword is CalElement)) continue;
                //
                string line = keyword.GetKeywordString();
                if (InpKeptElements.GetNumOfNodes(line) > 0) AddElementIds(line + keyword.GetDataString(), ids);
            }
            return ids;
        }
        private static void AddElementIds(string data, HashSet<int> ids)
        {
            List<string> dataSet = new List<string>();
            foreach (string line in data.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("**")) continue;
                if (line[0] == '*')
                {
                    AddElementIds(dataSet, ids);
                    dataSet.Clear();
                }
                dataSet.Add(line);
            }
            AddElementIds(dataSet, ids);
        }
        private static void AddElementIds(List<string> dataSet, HashSet<int> ids)
        {
            if (dataSet.Count > 1 && new InpKeywordLine(dataSet[0]).Keyword == "*ELEMENT")
                ids.UnionWith(InpKeptElements.GetElementIds(dataSet.ToArray()));
        }
        public CaeGlobals.OrderedDictionary<int[], CalculixUserKeyword> AddTo(List<CalculixKeyword> keywords)
        {
            CaeGlobals.OrderedDictionary<int[], CalculixUserKeyword> userKeywords =
                new CaeGlobals.OrderedDictionary<int[], CalculixUserKeyword>("User Calculix keywords");
            foreach (var place in _places)
            {
                int[] indices = place.Item3 == null || keywords == null ? null : GetIndices(place.Item3, place.Item4, keywords);
                if (indices == null)
                {
                    indices = place.Item2;
                    InpFileReader.AddWarning("The place of a user keyword of the model could not be found again, check it in " +
                                             "the keyword editor: " + place.Item1.FirstLine);
                }
                if (keywords != null) Output.CalculixFileWriter.AddUserKeywordByIndices(keywords, indices, place.Item1);
                userKeywords.Add(indices, place.Item1);
            }
            return userKeywords;
        }
        private static int[] GetIndices(List<object> path, object previous, List<CalculixKeyword> keywords)
        {
            int index;
            List<int> indices = new List<int>();
            foreach (object identity in path)
            {
                index = keywords.FindIndex(keyword => identity.Equals(GetIdentity(keyword)));
                if (index < 0) return null;
                indices.Add(index);
                keywords = keywords[index].Keywords;
            }
            index = 0;
            if (previous != null)
            {
                index = keywords.FindIndex(keyword => previous.Equals(GetIdentity(keyword))) + 1;
                if (index == 0) return null;
            }
            while (index < keywords.Count && keywords[index] is CalculixUserKeyword) index++;
            indices.Add(index);
            return indices.ToArray();
        }
        private static object GetIdentity(CalculixKeyword keyword)
        {
            if (keyword is CalculixUserKeyword) return keyword;
            else if (keyword is CalMaterial material) return material.GetBase;
            else if (keyword is CalSurfaceInteraction surfaceInteraction) return surfaceInteraction.GetBase;
            else if (keyword is CalStepHeader step) return step.GetBase;
            else if (keyword is CalTitle title)
            {
                // The title of a step
                if (title.Keywords.Count > 0 && title.Keywords[0] is CalStepHeader titleStep)
                    return (title.Title, titleStep.GetBase);
                return title.Title;
            }
            return keyword.GetType().Name + "|" + keyword.GetKeywordString();
        }
    }
}
