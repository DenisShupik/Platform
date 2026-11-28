using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Shared.Generator;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;
using static Shared.Generator.SyntaxExtensions;

namespace Shared.Presentation.Generator;

internal static class ResultJsonSyntaxFactory
{
    private const string Namespace = "Shared.Presentation.Convertors";

    public static CompilationUnitSyntax CreateFactory(int maximumErrorCount) =>
        CreateCompilationUnit(CreateFactoryDeclaration(maximumErrorCount));

    public static CompilationUnitSyntax CreateConverter(int errorCount) =>
        CreateCompilationUnit(CreateConverterDeclaration(errorCount));

    private static CompilationUnitSyntax CreateCompilationUnit(params MemberDeclarationSyntax[] members) =>
        CompilationUnit()
            .AddUsings(
                UsingDirective(ParseName("System")),
                UsingDirective(ParseName("System.Text.Json")),
                UsingDirective(ParseName("System.Text.Json.Serialization")),
                UsingDirective(ParseName("Shared.Domain.Abstractions.Errors")),
                UsingDirective(ParseName("Shared.Domain.Abstractions.Results")))
            .AddMembers(
                FileScopedNamespaceDeclaration(ParseName(Namespace))
                    .AddMembers(members))
            .ApplyGeneratorDefaults();

    private static ClassDeclarationSyntax CreateFactoryDeclaration(int maximumErrorCount) =>
        ClassDeclaration("ResultJsonConverterFactory")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.SealedKeyword))
            .AddBaseListTypes(SimpleBaseType(IdentifierName("JsonConverterFactory")))
            .AddMembers(
                CreateFactoryInstanceProperty(),
                ConstructorDeclaration("ResultJsonConverterFactory")
                    .AddModifiers(Token(SyntaxKind.PrivateKeyword))
                    .WithBody(Block()),
                CreateCanConvertMethod(maximumErrorCount),
                CreateConverterFactoryMethod(maximumErrorCount));

    private static PropertyDeclarationSyntax CreateFactoryInstanceProperty() =>
        PropertyDeclaration(IdentifierName("ResultJsonConverterFactory"), "Instance")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword))
            .WithAccessorList(AccessorList(SingletonList(
                AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                    .WithSemicolonToken(Token(SyntaxKind.SemicolonToken)))))
            .WithInitializer(EqualsValueClause(
                ImplicitObjectCreationExpression().WithArgumentList(ArgumentList())))
            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken));

    private static MethodDeclarationSyntax CreateCanConvertMethod(int maximumErrorCount)
    {
        var genericDefinition = IdentifierName("genericDefinition");
        var supportedDefinitions = Enumerable.Range(1, maximumErrorCount)
            .Select(errorCount => (ExpressionSyntax)BinaryExpression(
                SyntaxKind.EqualsExpression,
                genericDefinition,
                TypeOfExpression(ResultType(errorCount, unbound: true))))
            .Aggregate((left, right) => BinaryExpression(SyntaxKind.LogicalOrExpression, left, right));

        return MethodDeclaration(PredefinedType(Token(SyntaxKind.BoolKeyword)), "CanConvert")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.OverrideKeyword))
            .AddParameterListParameters(
                Parameter(Identifier("typeToConvert")).WithType(IdentifierName("Type")))
            .WithBody(Block(
                IfStatement(
                    PrefixUnaryExpression(
                        SyntaxKind.LogicalNotExpression,
                        Member(IdentifierName("typeToConvert"), "IsGenericType")),
                    ReturnStatement(LiteralExpression(SyntaxKind.FalseLiteralExpression))),
                LocalDeclarationStatement(
                    VariableDeclaration(IdentifierName("var"))
                        .AddVariables(
                            VariableDeclarator("genericDefinition")
                                .WithInitializer(EqualsValueClause(
                                    Invoke(Member(
                                        IdentifierName("typeToConvert"),
                                        "GetGenericTypeDefinition")))))),
                ReturnStatement(supportedDefinitions)));
    }

    private static MethodDeclarationSyntax CreateConverterFactoryMethod(int maximumErrorCount)
    {
        var genericArguments = LocalDeclarationStatement(
            VariableDeclaration(IdentifierName("var"))
                .AddVariables(
                    VariableDeclarator("genericArguments")
                        .WithInitializer(EqualsValueClause(
                            Invoke(Member(IdentifierName("typeToConvert"), "GetGenericArguments"))))));

        var converterTypeArms = Enumerable.Range(1, maximumErrorCount)
            .Select(errorCount => SwitchExpressionArm(
                ConstantPattern(NumericLiteral(errorCount + 1)),
                TypeOfExpression(ConverterType(errorCount, unbound: true))))
            .Append(SwitchExpressionArm(
                DiscardPattern(),
                ThrowExpression(
                    ObjectCreationExpression(IdentifierName("InvalidOperationException"))
                        .AddArgumentListArguments(
                            Argument(StringLiteral("Unsupported Result arity."))))));

        var converterType = LocalDeclarationStatement(
            VariableDeclaration(IdentifierName("var"))
                .AddVariables(
                    VariableDeclarator("converterType")
                        .WithInitializer(EqualsValueClause(
                            SwitchExpression(Member(IdentifierName("genericArguments"), "Length"))
                                .WithArms(SeparatedList(converterTypeArms))))));

        var closedConverterType = Invoke(
            Member(IdentifierName("converterType"), "MakeGenericType"),
            Argument(IdentifierName("genericArguments")));
        var createConverter = Invoke(
            Member(IdentifierName("Activator"), "CreateInstance"),
            Argument(closedConverterType),
            Argument(IdentifierName("options")));
        var returnConverter = ReturnStatement(
            CastExpression(
                IdentifierName("JsonConverter"),
                PostfixUnaryExpression(
                    SyntaxKind.SuppressNullableWarningExpression,
                    createConverter)));

        return MethodDeclaration(NullableType(IdentifierName("JsonConverter")), "CreateConverter")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.OverrideKeyword))
            .AddParameterListParameters(
                Parameter(Identifier("typeToConvert")).WithType(IdentifierName("Type")),
                Parameter(Identifier("options")).WithType(IdentifierName("JsonSerializerOptions")))
            .WithBody(Block(genericArguments,
                ExpressionStatement(Invoke(IdentifierName("ResultJsonErrorCase").Member("ValidateDiscriminators"),
                    Argument(Invoke(IdentifierName("genericArguments").Member("AsSpan"), Argument(NumericLiteral(1)))))),
                converterType, returnConverter));
    }

    private static ClassDeclarationSyntax CreateConverterDeclaration(int errorCount)
    {
        var resultType = ResultType(errorCount);
        var typeParameters = new[] { TypeParameter("TValue") }.Concat(ErrorTypeParameters(errorCount)).ToArray();
        var cases = Enumerable.Range(1, errorCount).Select(index =>
            Argument(ObjectCreationExpression(GenericName("ResultJsonErrorCase")
                    .AddTypeArgumentListArguments(resultType, ErrorType(index)))
                .AddArgumentListArguments(Argument(IdentifierName("options")),
                    Argument(StaticLambda("error", IdentifierName("error"))))));

        var constructor = ConstructorDeclaration("ResultJsonConverter")
            .AddModifiers(Token(SyntaxKind.PublicKeyword))
            .AddParameterListParameters(Parameter(Identifier("options")).WithType(IdentifierName("JsonSerializerOptions")))
            .WithInitializer(ConstructorInitializer(SyntaxKind.BaseConstructorInitializer)
                .AddArgumentListArguments(new[] { Argument(IdentifierName("options")) }.Concat(cases).ToArray()))
            .WithBody(Block());

        var fromValue = MethodDeclaration(resultType, "FromValue")
            .AddModifiers(Token(SyntaxKind.ProtectedKeyword), Token(SyntaxKind.OverrideKeyword))
            .AddParameterListParameters(Parameter(Identifier("value")).WithType(IdentifierName("TValue")))
            .WithExpressionBody(ArrowExpressionClause(IdentifierName("value")))
            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken));

        return ClassDeclaration("ResultJsonConverter")
            .AddModifiers(Token(SyntaxKind.InternalKeyword), Token(SyntaxKind.SealedKeyword))
            .AddTypeParameterListParameters(typeParameters)
            .AddBaseListTypes(SimpleBaseType(GenericName("ResultJsonConverterBase")
                .AddTypeArgumentListArguments(IdentifierName("TValue"), resultType)))
            .AddConstraintClauses(TypeParameterConstraintClause("TValue")
                .AddConstraints(TypeConstraint(IdentifierName("notnull"))))
            .AddConstraintClauses(ErrorConstraints(errorCount))
            .AddMembers(constructor, fromValue, CreateWriteContents(errorCount));
    }

    private static MethodDeclarationSyntax CreateWriteContents(int errorCount)
    {
        var single = errorCount == 1;
        var read = Invoke(IdentifierName("result").Member(single ? "TryGetValueOrError" : "TryGetValue"),
            OutVarArgument("value"), OutVarArgument(single ? "error" : "failure"));
        var writer = Argument(IdentifierName("writer"));
        var options = Argument(IdentifierName("options"));
        var statements = new List<StatementSyntax>
        {
            IfStatement(read, Block(
                ExpressionStatement(Invoke(IdentifierName("WriteValue"), writer, Argument(IdentifierName("value")), options)),
                ReturnStatement()))
        };
        if (!single)
        {
            var tuple = TupleType(SeparatedList(new[]
            {
                TupleElement(PredefinedType(Token(SyntaxKind.IntKeyword))), TupleElement(IdentifierName("Error"))
            }));
            var selectors = Enumerable.Range(0, errorCount).Select(index => Argument(StaticLambda("e",
                TupleExpression(SeparatedList(new[] { Argument(NumericLiteral(index)), Argument(IdentifierName("e")) })))));
            var match = InvocationExpression(IdentifierName("failure").GenericMember("Match", tuple))
                .WithArgumentList(ArgumentList(SeparatedList(selectors)));
            var variables = ParenthesizedVariableDesignation(SeparatedList<VariableDesignationSyntax>(
                new[] { SingleVariableDesignation(Identifier("index")), SingleVariableDesignation(Identifier("error")) }));
            statements.Add(ExpressionStatement(AssignmentExpression(SyntaxKind.SimpleAssignmentExpression,
                DeclarationExpression(IdentifierName("var"), variables), match)));
        }

        statements.Add(ExpressionStatement(Invoke(IdentifierName("WriteError"), writer,
            Argument(single ? NumericLiteral(0) : IdentifierName("index")), Argument(IdentifierName("error")), options)));

        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "WriteContents")
            .AddModifiers(Token(SyntaxKind.ProtectedKeyword), Token(SyntaxKind.OverrideKeyword))
            .AddParameterListParameters(
                Parameter(Identifier("writer")).WithType(IdentifierName("Utf8JsonWriter")),
                Parameter(Identifier("result")).WithType(ResultType(errorCount)),
                Parameter(Identifier("options")).WithType(IdentifierName("JsonSerializerOptions")))
            .WithBody(Block(statements));
    }

    private static InvocationExpressionSyntax Invoke(
        ExpressionSyntax expression,
        params ArgumentSyntax[] arguments) =>
        InvocationExpression(expression).AddArgumentListArguments(arguments);

    private static MemberAccessExpressionSyntax Member(ExpressionSyntax expression, string name) =>
        MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            expression,
            IdentifierName(name));

    private static LiteralExpressionSyntax StringLiteral(string value) =>
        LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(value));

    private static LiteralExpressionSyntax NumericLiteral(int value) =>
        LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(value));

    private static TypeParameterSyntax[] ErrorTypeParameters(int errorCount) =>
        Enumerable.Range(1, errorCount)
            .Select(index => TypeParameter($"TError{index}"))
            .ToArray();

    private static TypeParameterConstraintClauseSyntax[] ErrorConstraints(int errorCount) =>
        Enumerable.Range(1, errorCount)
            .Select(index => TypeParameterConstraintClause($"TError{index}")
                .AddConstraints(TypeConstraint(IdentifierName("Error"))))
            .ToArray();

    private static TypeSyntax ErrorType(int index) => IdentifierName($"TError{index}");

    private static TypeSyntax ResultType(int errorCount, bool unbound = false) =>
        unbound
            ? UnboundGenericType("Result", errorCount + 1)
            : GenericName("Result").AddTypeArgumentListArguments(
                new[] { (TypeSyntax)IdentifierName("TValue") }
                    .Concat(Enumerable.Range(1, errorCount).Select(ErrorType))
                    .ToArray());

    private static TypeSyntax ConverterType(int errorCount, bool unbound = false) =>
        unbound
            ? UnboundGenericType("ResultJsonConverter", errorCount + 1)
            : GenericName("ResultJsonConverter").AddTypeArgumentListArguments(
                new[] { (TypeSyntax)IdentifierName("TValue") }
                    .Concat(Enumerable.Range(1, errorCount).Select(ErrorType))
                    .ToArray());

    private static TypeSyntax UnboundGenericType(string name, int arity)
    {
        var arguments = new List<SyntaxNodeOrToken>(arity * 2 - 1);
        for (var index = 0; index < arity; index++)
        {
            if (index > 0) arguments.Add(Token(SyntaxKind.CommaToken));
            arguments.Add(OmittedTypeArgument());
        }

        return GenericName(name).WithTypeArgumentList(
            TypeArgumentList(SeparatedList<TypeSyntax>(arguments)));
    }
}
