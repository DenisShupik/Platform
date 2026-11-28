using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Shared.Generator;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;
using static Shared.Generator.SyntaxExtensions;

namespace Shared.Presentation.Generator;

public sealed partial class Generator
{
    private static readonly NameSyntax HttpResultsNamespace = ParseName("global::Microsoft.AspNetCore.Http.HttpResults");
    private static readonly NameSyntax TypedResults = ParseName("global::Microsoft.AspNetCore.Http.TypedResults");
    private static readonly NameSyntax PresentationAbstractions = ParseName("global::Shared.Presentation.Abstractions");

    private static readonly SyntaxList<AttributeListSyntax> GeneratedMethodAttributes = List(new[]
    {
        EndpointAttribute("global::System.CodeDom.Compiler.GeneratedCodeAttribute",
            AttributeArgument(StringLiteral("Shared.Presentation.Generator")), AttributeArgument(StringLiteral("1.0.0"))),
        EndpointAttribute("global::System.Diagnostics.DebuggerNonUserCodeAttribute"),
        EndpointAttribute("global::System.Runtime.CompilerServices.CompilerGeneratedAttribute")
    });

    private static void AddEndpointSource(SourceProductionContext context, string hintName,
        INamespaceSymbol scope, ClassDeclarationSyntax declaration)
    {
        MemberDeclarationSyntax member = scope.IsGlobalNamespace
            ? declaration
            : FileScopedNamespaceDeclaration(ParseName(scope.ToDisplayString())).AddMembers(declaration);
        var source = CompilationUnit().AddMembers(member).ApplyGeneratorDefaults();
        context.AddSource(hintName, SourceText.From(source.ToFullString(), Encoding.UTF8));
    }

    private static ClassDeclarationSyntax CreateEndpointRegistration(
        INamedTypeSymbol apiType, EndpointSpecification specification, string mapMethod, string endpointMethod)
    {
        var request = specification.RequestType;
        var contract = QualifiedGeneric(PresentationAbstractions, "IGeneratedEndpoint",
            EndpointType(request), EndpointType(specification.HandlerType));
        var handler = EndpointType(apiType).Member(endpointMethod);
        var map = InvocationExpression(ParseName("global::Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions").Member(mapMethod))
            .AddArgumentListArguments(Argument(IdentifierName("endpoints")), Argument(IdentifierName("pattern")), Argument(handler));
        var withName = InvocationExpression(ParseName("global::Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions").Member("WithName"))
            .AddArgumentListArguments(Argument(map), Argument(NameOf(handler)));

        var method = MethodDeclaration(ParseName("global::Microsoft.AspNetCore.Builder.RouteHandlerBuilder"), "Map")
            .WithAttributeLists(GeneratedMethodAttributes)
            .AddModifiers(Token(SyntaxKind.StaticKeyword))
            .WithExplicitInterfaceSpecifier(ExplicitInterfaceSpecifier(contract))
            .AddParameterListParameters(
                Parameter(Identifier("endpoints")).WithType(ParseName("global::Microsoft.AspNetCore.Routing.IEndpointRouteBuilder")),
                Parameter(Identifier("pattern")).WithType(PredefinedType(Token(SyntaxKind.StringKeyword))))
            .WithExpressionBody(ArrowExpressionClause(withName))
            .WithSemicolonToken(Token(SyntaxKind.SemicolonToken));

        var declaration = ClassDeclaration(SymbolIdentifier(request.Name));
        if (request.DeclaredAccessibility == Accessibility.Public)
            declaration = declaration.AddModifiers(Token(SyntaxKind.PublicKeyword));
        else if (request.DeclaredAccessibility == Accessibility.Internal)
            declaration = declaration.AddModifiers(Token(SyntaxKind.InternalKeyword));
        if (request.IsSealed) declaration = declaration.AddModifiers(Token(SyntaxKind.SealedKeyword));
        return declaration.AddModifiers(Token(SyntaxKind.PartialKeyword))
            .AddBaseListTypes(SimpleBaseType(contract)).AddMembers(method);
    }

    private static MethodDeclarationSyntax CreateEndpointMethod(EndpointSpecification specification,
        string methodName, string summary, TypeSyntax responseType, List<StatementSyntax> statements)
    {
        var task = QualifiedGeneric(ParseName("global::System.Threading.Tasks"), "Task", responseType);
        return MethodDeclaration(task, methodName)
            .WithAttributeLists(GeneratedMethodAttributes)
            .AddAttributeLists(EndpointAttribute("global::Microsoft.AspNetCore.Http.EndpointSummaryAttribute",
                AttributeArgument(StringLiteral(summary))))
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword), Token(SyntaxKind.AsyncKeyword))
            .AddParameterListParameters(
                Parameter(Identifier("request")).WithType(EndpointType(specification.RequestType)),
                Parameter(Identifier("handler")).WithType(EndpointType(specification.HandlerType))
                    .AddAttributeLists(EndpointAttribute("global::Microsoft.AspNetCore.Mvc.FromServicesAttribute")),
                Parameter(Identifier("cancellationToken")).WithType(ParseName("global::System.Threading.CancellationToken")))
            .WithBody(Block(statements))
            .WithLeadingTrivia(SummaryComment(summary));
    }

    private static SyntaxTrivia SummaryComment(string summary)
    {
        var content = new List<XmlNodeSyntax>();
        foreach (var line in summary.Replace("\r", string.Empty).Split('\n'))
        {
            content.Add(XmlNewLine("\r\n"));
            content.Add(XmlText(" " + line.Trim()));
        }
        content.Add(XmlNewLine("\r\n"));
        content.Add(XmlText(" "));
        return Trivia(DocumentationComment(XmlText(" "), XmlSummaryElement(List(content)),
            XmlText(XmlTextNewLine("\r\n", continueXmlDocumentationComment: false))));
    }

    private static LocalDeclarationStatementSyntax CreateHandlerCall(INamedTypeSymbol requestType,
        List<ExpressionSyntax> assignments)
    {
        var request = ObjectCreationExpression(EndpointType(requestType))
            .WithInitializer(InitializerExpression(SyntaxKind.ObjectInitializerExpression, SeparatedList(assignments)));
        var call = InvocationExpression(IdentifierName("handler").Member("HandleAsync"))
            .AddArgumentListArguments(Argument(request), Argument(IdentifierName("cancellationToken")));
        return LocalDeclarationStatement(VariableDeclaration(IdentifierName("var"))
            .AddVariables(VariableDeclarator("result").WithInitializer(EqualsValueClause(AwaitExpression(call)))));
    }

    private static void AddHttpResultStatements(List<StatementSyntax> statements, TypeSyntax responseType,
        HttpResultBranch success, List<(ITypeSymbol Type, HttpResultBranch Branch)> errors, bool isSuccessOr,
        bool isGeneratedResult, INamedTypeSymbol? statelessMarker, string cacheName, List<MemberDeclarationSyntax> cacheFields)
    {
        var result = IdentifierName("result");
        var single = isGeneratedResult && errors.Count == 1;
        var failure = OutVarArgument(single ? "error" : "failure");
        ExpressionSyntax hasValue = isSuccessOr
            ? PrefixUnaryExpression(SyntaxKind.LogicalNotExpression,
                InvocationExpression(result.Member(single ? "TryGetError" : "TryGetFailure")).AddArgumentListArguments(failure))
            : InvocationExpression(result.Member(single ? "TryGetValueOrError" : "TryGetValue"))
                .AddArgumentListArguments(OutVarArgument("value"), failure);
        statements.Add(IfStatement(hasValue, ReturnStatement(success.Create(isSuccessOr ? result : IdentifierName("value")))));

        var matchArguments = new List<ArgumentSyntax>(errors.Count);
        for (var index = 0; index < errors.Count; index++)
        {
            var (type, branch) = errors[index];
            var error = IdentifierName(isGeneratedResult ? "error" : $"error{index + 1}");
            var response = CreateErrorResponse(type, branch, error, statelessMarker, responseType, cacheName,
                $"Error{index + 1}", cacheFields);
            if (single)
            {
                statements.Add(ReturnStatement(response));
                return;
            }

            if (isGeneratedResult)
            {
                matchArguments.Add(Argument(StaticLambda(error.Identifier.ValueText, response)));
            }
            else
            {
                var tryGet = InvocationExpression(IdentifierName("failure").GenericMember("TryGet", EndpointType(type)))
                    .AddArgumentListArguments(OutVarArgument(error.Identifier.ValueText));
                statements.Add(IfStatement(tryGet, ReturnStatement(response)));
            }
        }

        if (isGeneratedResult)
            statements.Add(ReturnStatement(InvocationExpression(IdentifierName("failure").GenericMember("Match", responseType))
                .WithArgumentList(ArgumentList(SeparatedList(matchArguments)))));
        else
            statements.Add(ThrowStatement(ObjectCreationExpression(ParseName("global::System.InvalidOperationException"))
                .AddArgumentListArguments(Argument(StringLiteral("Generated endpoint received an invalid failure.")))));
    }

    private static ExpressionSyntax CreateErrorResponse(ITypeSymbol type, HttpResultBranch branch,
        IdentifierNameSyntax error, INamedTypeSymbol? statelessMarker, TypeSyntax responseType, string cacheName,
        string fieldName, List<MemberDeclarationSyntax> cacheFields)
    {
        var response = branch.Create(error);
        if (type is not INamedTypeSymbol named || !named.AllInterfaces.Any(contract =>
                SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, statelessMarker) &&
                SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], named)))
            return response;

        var singleton = QualifiedGeneric(ParseName("global::Shared.Domain.Abstractions.Errors"),
            "IStatelessError", EndpointType(type)).Member("Instance");
        cacheFields.Add(FieldDeclaration(VariableDeclaration(responseType)
                .AddVariables(VariableDeclarator(fieldName).WithInitializer(EqualsValueClause(branch.Create(singleton)))))
            .AddModifiers(Token(SyntaxKind.InternalKeyword), Token(SyntaxKind.StaticKeyword), Token(SyntaxKind.ReadOnlyKeyword)));
        var isShared = InvocationExpression(ParseName("global::System.Object").Member("ReferenceEquals"))
            .AddArgumentListArguments(Argument(error), Argument(singleton));
        return ConditionalExpression(isShared, IdentifierName(cacheName).Member(fieldName), response);
    }

    private sealed class HttpResultBranch(TypeSyntax resultType, Func<ExpressionSyntax, ExpressionSyntax> create)
    {
        public TypeSyntax ResultType { get; } = resultType;
        public ExpressionSyntax Create(ExpressionSyntax value) => create(value);

        public static HttpResultBranch NoContent() => new(
            QualifiedName(HttpResultsNamespace, IdentifierName("NoContent")),
            _ => InvocationExpression(TypedResults.Member("NoContent")));

        public static HttpResultBranch Typed(string name, ITypeSymbol type) => new(
            QualifiedGeneric(HttpResultsNamespace, name, EndpointType(type)),
            value => InvocationExpression(TypedResults.Member(name)).AddArgumentListArguments(Argument(value)));

        public static HttpResultBranch Custom(string name, ITypeSymbol type)
        {
            var result = QualifiedGeneric(PresentationAbstractions, name, EndpointType(type));
            return new HttpResultBranch(result, value => ObjectCreationExpression(result).AddArgumentListArguments(Argument(value)));
        }

        public static HttpResultBranch CreatedAtRoute(ITypeSymbol type, string targetMethod, string routeProperty) =>
            new(QualifiedGeneric(HttpResultsNamespace, "CreatedAtRoute", EndpointType(type)), value =>
            {
                var key = ImplicitElementAccess(BracketedArgumentList(SingletonSeparatedList(Argument(StringLiteral(routeProperty)))));
                var routeValues = ObjectCreationExpression(ParseName("global::Microsoft.AspNetCore.Routing.RouteValueDictionary"))
                    .WithInitializer(InitializerExpression(SyntaxKind.ObjectInitializerExpression,
                        SingletonSeparatedList<ExpressionSyntax>(AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, key, value))));
                return InvocationExpression(TypedResults.Member("CreatedAtRoute")).AddArgumentListArguments(
                    Argument(value), Argument(NameOf(IdentifierName(targetMethod))), Argument(routeValues));
            });
    }

    private static TypeSyntax EndpointType(ITypeSymbol type) => ParseTypeName(type.ToDisplayString(FullyQualifiedTypeFormat));

    private static SyntaxToken SymbolIdentifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None
            ? Identifier(name)
            : Identifier(default, SyntaxKind.None, "@" + name, name, default);

    private static QualifiedNameSyntax QualifiedGeneric(NameSyntax scope, string name, params TypeSyntax[] arguments) =>
        QualifiedName(scope, GenericName(name).AddTypeArgumentListArguments(arguments));

    private static AttributeListSyntax EndpointAttribute(string type, params AttributeArgumentSyntax[] arguments)
    {
        var attribute = Attribute(ParseName(type));
        if (arguments.Length > 0) attribute = attribute.AddArgumentListArguments(arguments);
        return AttributeList(SingletonSeparatedList(attribute));
    }

    private static InvocationExpressionSyntax NameOf(ExpressionSyntax expression) =>
        InvocationExpression(IdentifierName("nameof")).AddArgumentListArguments(Argument(expression));

    private static LiteralExpressionSyntax StringLiteral(string value) =>
        LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(value));
}
