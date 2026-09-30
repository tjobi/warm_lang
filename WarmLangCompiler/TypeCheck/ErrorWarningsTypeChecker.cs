using WarmLangAST;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using WarmLangLexerParser;
using WarmLangUtility;
using WarmLangUtility.ErrorReporting;

namespace WarmLangCompiler.TypeCheck;

internal static class ErrorWarningsTypeChecker
{
    internal static void ReportBinaryOperatorCannotBeApplied(this ErrorWarrningBag bag, TextLocation loc, Operator op, Typ left, Typ right)
    {
        var message = $"Operator '{op.Kind.AsString()}' cannot be applied to type '{left}' and '{right}' ";
        bag.Report(message, true, loc);
    }

    internal static void ReportUnaryOperatorCannotBeApplied(this ErrorWarrningBag bag, TextLocation loc, Operator op, Typ left)
    {
        var message = $"Operator '{op.Kind.AsString()}' cannot be applied to type '{left}'";
        bag.Report(message, true, loc);
    }

    internal static void ReportNameAlreadyDeclared(this ErrorWarrningBag bag, LocatableName name)
    {
        var message = $"A variable, function, or type named '{name}' is already defined in this scope";
        bag.Report(message, true, name.Location);
    }

    internal static void ReportTypeAlreadyDeclared(this ErrorWarrningBag bag, TName name) => ReportTypeAlreadyDeclared(bag, name.Location, name.Name);
    internal static void ReportTypeAlreadyDeclared(this ErrorWarrningBag bag, TextLocation location, string name)
    {
        var message = $"A type named '{name}' is already defined";
        bag.Report(message, true, location);
    }

    internal static void ReportTypeParameterAlreadyDeclared(this ErrorWarrningBag bag, LocatableName name)
    {
        var message = $"A type parameter named '{name}' is already defined in this scope";
        bag.Report(message, true, name.Location);
    }

    internal static void ReportNameDoesNotExist(this ErrorWarrningBag bag, TextLocation location, string name)
    {
        var message = $"The name '{name}' does not exist in current scope";
        bag.Report(message, true, location);
    }

    internal static void ReportNameDoesNotExist(this ErrorWarrningBag bag, SyntaxToken name) => ReportNameDoesNotExist(bag, name.Location, name.Name!);

    internal static void ReportParameterDuplicateName(this ErrorWarrningBag bag, LocatableName name)
    {
        var message = $"The parameter '{name.Name}' is a duplicate";
        bag.Report(message, true, name.Location);
    }

    internal static void ReportCannotImplicitlyConvertToType(this ErrorWarrningBag bag, ILocatable location, Typ expected, Typ badBoi)
    {
        var message = $"Cannot implicitly convert type '{badBoi}' to '{expected}'";
        bag.Report(message, true, location);
    }

    internal static void ReportCannotConvertToType(this ErrorWarrningBag bag, ILocatable loc, Typ expected, Typ badBoi)
    {
        var message = $"Cannot convert type '{badBoi}' to '{expected}'";
        bag.Report(message, true, loc);
    }

    internal static void ReportCannotSubscriptIntoType(this ErrorWarrningBag bag, TextLocation location, Typ badBoi)
    {
        var message = $"Cannot apply subscripting [] to expression of type '{badBoi}'";
        bag.Report(message, true, location);
    }

    internal static void ReportFunctionCallMismatchArguments(this ErrorWarrningBag bag, TextLocation location, int expectedNumArgs, int realNumArgs, string? name = null)
    {
        //TODO: Go through the arguments, and find the ones that are missing.
        string message;
        if (name is not null) message = $"Function '{name}' expected {expectedNumArgs} arguments but got {realNumArgs}";
        else message = $"Called a function type expected {expectedNumArgs} arguments but got {realNumArgs}";
        bag.Report(message, true, location);
    }

    internal static void ReportMemberAlreadyExists(this ErrorWarrningBag bag, Member name)
    {
        bag.Report($"Member '{name}' already defined", true, name.Location);
    }

    internal static void ReportNameIsNotAFunction(this ErrorWarrningBag bag, TextLocation location, string name, Typ type)
    {
        var message = $"The name '{name}' of type '{type}' cannot be called";
        bag.Report(message, true, location);
    }

    internal static void ReportCannotReturnOutsideFunction(this ErrorWarrningBag bag, ILocatable retLocation)
    {
        var message = $"Invalid 'return' outside of function body";
        bag.Report(message, true, retLocation.Location);
    }

    internal static void ReportReturnIsMissingExpression(this ErrorWarrningBag bag, ILocatable retToken, Typ expectedType)
    {
        var message = $"The return requires an expression of type '{expectedType}'";
        bag.Report(message, true, retToken.Location);
    }

    internal static void ReportNotAllCodePathsReturn(this ErrorWarrningBag bag, Function function)
    {
        var message = $"All code paths of '{function}' must return value of type '{function.ReturnType}'";
        bag.Report(message, true, function.Location);
    }

    internal static void ReportReturnWithValueInVoidFunction(this ErrorWarrningBag bag, ILocatable retToken, Function function)
    {
        var message = $"The function '{function}' returns void, so the return keyword must not be followed by an expression";
        bag.Report(message, true, retToken.Location);
    }

    internal static void ReportInvalidLeftSideOfAssignment(this ErrorWarrningBag bag, TextLocation location)
    {
        var message = $"The left-hand side of an assignment must be a variable or a subscript";
        bag.Report(message, true, location);
    }

    internal static void ReportTypeOfEmptyListMustBeExplicit(this ErrorWarrningBag bag, TextLocation location)
    {
        var message = $"The type of empty list must be explicit unless used for variable declaration. Looks like '[]int' for int";
        bag.Report(message, true, location);
    }

    internal static void ReportSubscriptTargetIsReadOnly(this ErrorWarrningBag bag, Typ type, TextLocation location)
    {
        var message = $"Cannot assign to subscript of '{type}' -- it is readonly";
        bag.Report(message, true, location);
    }

    internal static void ReportProgramHasBothMainAndTopLevelStatements(this ErrorWarrningBag bag, TextLocation mainFunc)
    {
        var message = $"Program cannot contain both a main function and global statements";
        bag.Report(message, true, mainFunc);
    }

    internal static void ReportCouldNotFindMemberForType(this ErrorWarrningBag bag, TextLocation location, Typ type, string? name)
    {
        var message = $"Type '{type}' does not contain a definition for '{name ?? "<null>"}'. Are you sure you spelt it right?";
        bag.Report(message, true, location);
    }

    internal static void ReportExpectedFunctionName(this ErrorWarrningBag bag, TextLocation location)
    {
        var message = "Expected a function or a callable expression";
        bag.Report(message, true, location);
    }

    internal static void ReportExpectedVariableName(this ErrorWarrningBag bag, TextLocation location, string name)
    {
        var message = $"The name '{name}' is not variable but a function. Did you forget to call it?";
        bag.Report(message, true, location);
    }

    internal static void ReportLocalMemberFuncDeclaration(this ErrorWarrningBag bag, LocatableName funcNameToken, TextLocation typeLocation, Typ type)
    {
        var message = $"Function members cannot be declared in a local scope, move '{type}.{funcNameToken.Name}' outside of function body";
        bag.Report(message, true, TextLocation.FromTo(typeLocation, funcNameToken.Location));
    }

    internal static void ReportMemberFuncFirstParameterMustMatchOwner(this ErrorWarrningBag bag, TextLocation funcLocation, string name, Typ owner, Typ paramType)
    {
        var message = $"The first parameter of member function '{name}' must same as the owner type '{owner}' and not '{paramType}'. Did you forget the owner?";
        bag.Report(message, true, funcLocation);
    }

    internal static void ReportMemberFuncNoParameters(this ErrorWarrningBag bag, TextLocation funcLocation, string name, Typ owner)
    {
        var message = $"Member functions cannot take 0 parameters. The member function '{name}' must a parameter of type '{owner}' as its first";
        bag.Report(message, true, funcLocation);
    }

    internal static void ReportTypeNotFound(this ErrorWarrningBag bag, string name, TextLocation loc)
    {
        var message = $"The type '{name}' could not be found (are you sure it is spelt right?)";
        bag.Report(message, true, loc);
    }

    internal static void ReportNonGenericType(this ErrorWarrningBag bag, string name, TextLocation loc)
    {
        var message = $"The non-generic type '{name}' can not be used with type arguments";
        bag.Report(message, true, loc);
    }

    internal static void ReportCannotInstantiateTypeWithNew(this ErrorWarrningBag bag, Typ guiltyType, TextLocation loc)
    {
        var message = $"The type '{guiltyType}' cannot be instantiated with 'new' as it is either a primitive or a type parameter";
        bag.Report(message, true, loc);
    }

    internal static void ReportTypeHasNoSuchMember(this ErrorWarrningBag bag, Typ type, LocatableName member)
    {
        var message = $"The type '{type}' contains no definition for '{member.Name}' (are you sure it is spelt right?)";
        bag.Report(message, true, member.Location);
    }

    internal static void ReportCannotAssignToReadonlyMember(this ErrorWarrningBag bag, Typ type, string memberName, TextLocation location)
    {
        var message = $"Cannot assign to field '{type}.{memberName}' -- it is readonly";
        bag.Report(message, true, location);
    }

    internal static void ReportFunctionMismatchingTypeParameters(this ErrorWarrningBag bag, TextLocation location, int received, int expected)
    {
        var message = $"Generic function required {expected} type arguments but got {received}";
        bag.Report(message, true, location);
    }

    internal static void ReportGenericTypeMismatchingTypeArguments(this ErrorWarrningBag bag, string name, int received, int expected, ILocatable location)
    {
        var message = $"Using the generic type '{name}' requires {expected} type arguments but got {received}";
        bag.Report(message, true, location);
    }

    internal static void ReportFeatureNotImplemented(this ErrorWarrningBag bag, TextLocation location, string msg)
    {
        bag.Report("FEATURE MISSING - " + msg, true, location);
    }

    internal static void ReportVariablesCapturedByClosureAreLocal(this ErrorWarrningBag bag, TextLocation location, string name)
    {
        var message = $"'{name}' is captured by a closure, if you want mutability consider using a reference type (object, list).";
        bag.Report(message, false, location);
    }
    internal static void ReportTooManyParametersInLocal(this ErrorWarrningBag bag, Function symbol, TextLocation location, int maxLocalParameters)
    {
        var message = $"Local function '{symbol.Name}' has more than {maxLocalParameters} parameters, consider using an object";
        bag.Report(message, true, location);
    }

    internal static void ReportCannotAssignVoidToImplicitlyTypedVariable(this ErrorWarrningBag bag, LocatableName nameToken, TextLocation location)
    {
        var message = $"Cannot assign void to implicitly typed variable '{nameToken.Name}'";
        bag.Report(message, true, TextLocation.FromTo(nameToken.Location, location));
    }

    internal static void ReportTypeVoidIsNotValidHere(this ErrorWarrningBag bag, TextLocation location)
    {
        var message = $"The type 'void' is not valid in this context";
        bag.Report(message, true, location);
    }

    internal static void ReportFunctionIllegalVoidTypeArgument(this ErrorWarrningBag bag, Function called, TextLocation location)
    {
        var message = $"A type argument applied to function '{called.Name}' has type '{Typ.Void}' which is illegal";
        bag.Report(message, true, location);
    }

    internal static void ReportTypeIllegalVoidTypeArgument(this ErrorWarrningBag bag, Typ type, TextLocation location)
    {
        var message = $"'{Typ.Void}' was passed as a type argument for generic type '{type}' which is illegal";
        bag.Report(message, true, location);
    }

    internal static void ReportCannotInstantiateGenericTypeWithoutTypeArguments(this ErrorWarrningBag bag, TextLocation location, Typ type, int requiedTypeArgs)
    {
        var message = $"The generic type '{type}' requires {requiedTypeArgs} type argument(s)";
        bag.Report(message, true, location);
    }

    internal static void ReportFunctionCannotBeUsedWithTypeArguments(this ErrorWarrningBag bag, TextLocation location, Typ type)
    {
        var message = $"Non-generic function type '{type}' cannot be used with type arguments";
        bag.Report(message, true, location);
    }

    internal static void ReportMixImplicitAndExplicitLambdaParameters(this ErrorWarrningBag bag, TextLocation location)
    {
        var message = $"Cannot mix implicit and explicit parameters in lambda expression";
        bag.Report(message, true, location);
    }

    internal static void ReportGenericMethodCannotBeUsedWithoutTypeArgumentsForNonGenericType(
        this ErrorWarrningBag bag, TextLocation location, Function func, Typ ownerType)
    {
        var message = $"Unable to infer type arguments for generic method '{func.Name}' for non-generic type '{ownerType}'";
        bag.Report(message, true, location);
    }

    internal static void ReportCannotInstantiateNonGenericWithTypeArguments(
        this ErrorWarrningBag bag, 
        ILocatable location, Typ type)
    {
        var message = $"The non-generic type '{type}' cannot be used with type arguments";
        bag.Report(message, true, location);
    }

    internal static void ReportCannotInferTypeArgumentsForGenericMethodAccess(
        this ErrorWarrningBag bag, TextLocation location, Function func)
    {
        var message = $"Unable to infer type arguments of generic method '{func.Name}'";
        bag.Report(message, true, location);
    }

    internal static void ReportCannotCastFunctionType(this ErrorWarrningBag bag, ILocatable location)
    {
        var message = $"Impossible to cast function types";
        bag.Report(message, true, location.Location);
    }
}