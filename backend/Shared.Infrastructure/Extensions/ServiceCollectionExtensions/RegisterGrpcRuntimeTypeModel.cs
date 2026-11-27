using Microsoft.Extensions.DependencyInjection;
using ProtoBuf.Grpc.Configuration;
using ProtoBuf.Meta;
using Shared.Infrastructure.Grpc;

namespace Shared.Infrastructure.Extensions;

public static partial class ServiceCollectionExtensions
{
    public static IServiceCollection RegisterGrpcRuntimeTypeModel(this IServiceCollection services)
    {
        var model = CreateGrpcRuntimeTypeModel();
        var binderConfiguration = BinderConfiguration.Create([
            ProtoBufMarshallerFactory.Create(model, ProtoBufMarshallerFactory.Options.None)
        ]);
        var clientFactory = ClientFactory.Create(binderConfiguration);
        services.AddSingleton(binderConfiguration);
        services.AddSingleton(clientFactory);
        return services;
    }

    internal static RuntimeTypeModel CreateGrpcRuntimeTypeModel()
    {
        var model = RuntimeTypeModel.Create();
        var registeredTypes = new HashSet<Type>();
        model.AfterApplyDefaultBehaviour += (_, args) =>
        {
            foreach (var field in args.MetaType.GetFields())
            {
                var fieldType = field.ItemType ?? field.MemberType;
                if (fieldType.IsGenericType && fieldType.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
                {
                    foreach (var entryType in fieldType.GetGenericArguments())
                    {
                        RegisterValueObject(entryType);
                    }
                }
                else
                {
                    RegisterValueObject(fieldType);
                }
            }
        };

        return model;

        void RegisterValueObject(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (registeredTypes.Contains(type)) return;

            var vogenInterface = type.GetInterfaces().FirstOrDefault(candidate =>
                candidate.IsGenericType &&
                candidate.GetGenericTypeDefinition() == typeof(IVogen<,>) &&
                candidate.GetGenericArguments()[0] == type);
            if (vogenInterface is null) return;

            var primitiveType = vogenInterface.GetGenericArguments()[1];
            var metaType = model.Add(type, applyDefaultBehaviour: false);
            if (primitiveType == typeof(Guid))
            {
                metaType.SerializerType = typeof(GuidIdSerializer<>).MakeGenericType(type);
            }
            else
            {
                metaType.SetSurrogate(primitiveType);
            }

            // Later contracts can reference the same type after protobuf-net has frozen its mapping.
            registeredTypes.Add(type);
        }
    }
}
