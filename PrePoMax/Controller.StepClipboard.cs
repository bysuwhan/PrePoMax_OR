using CaeGlobals;
using CaeModel;
using System;

namespace PrePoMax
{
    public partial class Controller
    {
        public void AddStepItemCommand(string stepName, NamedClass item)
        {
            switch (item)
            {
                case HistoryOutput history: AddHistoryOutputCommand(stepName, history); break;
                case FieldOutput output: AddFieldOutputCommand(stepName, output); break;
                case BoundaryCondition bc: AddBoundaryConditionCommand(stepName, bc); break;
                case Load load: AddLoadCommand(stepName, load); break;
                case DefinedField field: AddDefinedFieldCommand(stepName, field); break;
                default: throw new NotSupportedException();
            }
        }
    }
}
