using System;
using System.Data.Entity.Core.Objects;
using System.ServiceModel.Channels;
using System.ServiceModel.Description;

namespace GeniView.Hardware.Service.Communication
{
    /// <summary>
    /// The Entity Framework POCO proxy type cannot be directly serialized or deserialized by the Windows Communication Foundation (WCF), 
    /// because the DataContractSerializer serialization engine can only serialize and deserialize known types. 
    /// The proxy type is not a known type. To serialize POCO proxies as POCO entities, use the ProxyDataContractResolver 
    /// class to map proxy types to POCO types during serialization.
    /// Source: https://msdn.microsoft.com/en-us/library/vstudio/ee705457(v=vs.100).aspx
    /// </summary>
    public class ApplyDataContractResolverAttribute : Attribute, IOperationBehavior
    {
        public ApplyDataContractResolverAttribute()
        {
        }

        public void AddBindingParameters(OperationDescription description, BindingParameterCollection parameters)
        {
        }

        public void ApplyClientBehavior(OperationDescription description, System.ServiceModel.Dispatcher.ClientOperation proxy)
        {
            DataContractSerializerOperationBehavior dataContractSerializerOperationBehavior =
                description.Behaviors.Find<DataContractSerializerOperationBehavior>();
            dataContractSerializerOperationBehavior.DataContractResolver =
                new ProxyDataContractResolver();
        }

        public void ApplyDispatchBehavior(OperationDescription description, System.ServiceModel.Dispatcher.DispatchOperation dispatch)
        {
            DataContractSerializerOperationBehavior dataContractSerializerOperationBehavior =
                description.Behaviors.Find<DataContractSerializerOperationBehavior>();
            dataContractSerializerOperationBehavior.DataContractResolver =
                new ProxyDataContractResolver();
        }

        public void Validate(OperationDescription description)
        {
            // Do validation.
        }
    }
}
