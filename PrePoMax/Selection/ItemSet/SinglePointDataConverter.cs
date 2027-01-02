// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Globalization;

namespace PrePoMax
{
    // Without a button the property grid would gray out the row of a point, so the row accepts text and discards it
    internal class SinglePointDataConverter : TypeConverter
    {
        // Methods                                                                                                                  
        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
        {
            if (sourceType == typeof(string) && context != null && context.PropertyDescriptor != null &&
                context.PropertyDescriptor.GetEditor(typeof(UITypeEditor)) is SinglePointDataEditor) return true;
            //
            return base.CanConvertFrom(context, sourceType);
        }
        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string && CanConvertFrom(context, typeof(string)))
                return context.PropertyDescriptor.GetValue(context.Instance);
            //
            return base.ConvertFrom(context, culture, value);
        }
    }
}
