// Accord Core Library
// The Accord.NET Framework
// http://accord-framework.net
//
// Copyright © César Souza, 2009-2017
// cesarsouza at gmail.com
//
//    This library is free software; you can redistribute it and/or
//    modify it under the terms of the GNU Lesser General Public
//    License as published by the Free Software Foundation; either
//    version 2.1 of the License, or (at your option) any later version.
//
//    This library is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
//    Lesser General Public License for more details.
//
//    You should have received a copy of the GNU Lesser General Public
//    License along with this library; if not, write to the Free Software
//    Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA  02110-1301  USA
//

using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CaeGlobals
{
    public partial class OrderedDictionary<TKey, TValue>
    {
        // Constructor                                                                                                              
        public OrderedDictionary(SerializationInfo info, StreamingContext context)
        {
            byte[] itemLayoutData = null;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_name":
                        _name = (string)entry.Value; break;
                    case "list":        // Compatibility v1.3.4
                    case "_list":
                        _list = (List<TKey>)entry.Value; break;
                    case "dictionary":  // Compatibility v1.3.4
                    case "_dictionary":
                        _dictionary = (Dictionary<TKey, TValue>)entry.Value;
                        break;
                    case "_itemLayout":
                        itemLayoutData = entry.Value as byte[];
                        break;
                }
            }
            // Compatibility v1.3.4
            if (String.IsNullOrEmpty(_name)) _name = "Ordered dictionary";
            if (_dictionary == null) _dictionary = new Dictionary<TKey, TValue>();
            if (_list == null) _list = new List<TKey>(_dictionary.Keys);
            //
            _itemLayout = DeserializeItemLayout(itemLayoutData);
        }
    }
}
