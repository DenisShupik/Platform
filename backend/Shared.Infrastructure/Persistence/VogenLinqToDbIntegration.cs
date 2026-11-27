using System.Linq.Expressions;
using System.Reflection;
using LinqToDB.EntityFrameworkCore;
using LinqToDB.Internal.Mapping;
using LinqToDB.Mapping;
using LinqToDB.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Shared.Domain.Interfaces;

namespace Shared.Infrastructure.Persistence;

internal sealed class VogenLinqToDbIntegration : LinqToDBForEFToolsImplDefault
{
    static VogenLinqToDbIntegration()
    {
        LinqToDBForEFTools.Implementation = new VogenLinqToDbIntegration();
    }

    public static void Initialize() => LinqToDBForEFTools.Initialize();

    public override IMetadataReader CreateMetadataReader(IModel? model, IInfrastructure<IServiceProvider>? accessor)
    {
        var reader = base.CreateMetadataReader(model, accessor);
        return model is null ? reader : new VogenMetadataReader(reader, model);
    }

    private sealed class VogenMetadataReader(IMetadataReader reader, IModel model) : IMetadataReader
    {
        public MappingAttribute[] GetAttributes(Type type) => reader.GetAttributes(type);

        public MappingAttribute[] GetAttributes(Type type, MemberInfo memberInfo)
        {
            var attributes = reader.GetAttributes(type, memberInfo);
            var property = model.FindEntityType(type)?.FindProperty(memberInfo.Name);
            var converter = property?.GetValueConverter() ?? property?.FindTypeMapping()?.Converter;

            return converter?.GetType() is { IsGenericType: true } converterType &&
                   converterType.GetGenericTypeDefinition() == typeof(VogenValueConverter<,>) &&
                   typeof(IId).IsAssignableFrom(converter.ModelClrType)
                ? attributes.Select(MarkIdConverter).ToArray()
                : attributes;
        }

        public MemberInfo[] GetDynamicColumns(Type type) => reader.GetDynamicColumns(type);

        public string GetObjectID() => $"{nameof(VogenMetadataReader)}.{reader.GetObjectID()}";

        private static MappingAttribute MarkIdConverter(MappingAttribute attribute)
        {
            if (attribute is not ValueConverterAttribute { ValueConverter: { } converter } conversion)
            {
                return attribute;
            }

            // A Vogen ID stores its underlying value. It can be compared to the same database
            // value supplied by another SQL source, such as UNNEST or a JSON payload.
            return new ValueConverterAttribute
            {
                Configuration = conversion.Configuration,
                ValueConverter = new StorageTransparentConverter(converter)
            };
        }
    }

    private sealed class StorageTransparentConverter(IValueConverter converter) : IValueConverter, IStorageTransparentConverter
    {
        public bool HandlesNulls => converter.HandlesNulls;
        public LambdaExpression FromProviderExpression => converter.FromProviderExpression;
        public LambdaExpression ToProviderExpression => converter.ToProviderExpression;
    }
}
