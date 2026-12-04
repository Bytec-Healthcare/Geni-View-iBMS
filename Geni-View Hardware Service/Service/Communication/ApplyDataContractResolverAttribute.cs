using CoreWCF.Channels;
using CoreWCF.Description;
using CoreWCF.Dispatcher;
using System;

namespace GeniView.Hardware.Service.Communication
{
    /// <summary>
    /// Kept so existing operation attributes still attach. EF Core does not emit
    /// proxy types, so no data-contract resolver is required.
    /// </summary>
    public class ApplyDataContractResolverAttribute : Attribute, IOperationBehavior
    {
        public void AddBindingParameters(OperationDescription description, BindingParameterCollection parameters)
        {
        }

        public void ApplyClientBehavior(OperationDescription description, ClientOperation proxy)
        {
        }

        public void ApplyDispatchBehavior(OperationDescription description, DispatchOperation dispatch)
        {
        }

        public void Validate(OperationDescription description)
        {
        }
    }
}
