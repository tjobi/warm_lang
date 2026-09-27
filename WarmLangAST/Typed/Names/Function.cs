using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public class Function : Variable
{
    public Function(LocatableName name,
                    ImmutableArray<TParameter>? typeParameters,
                    ImmutableArray<Parameter> parameters,
                    TFun type,
                    Typ? ownerType = null,
                    bool isGlobal = true)
    : base(name, type)
    {
        TypeParameters = typeParameters ?? [];
        Parameters = parameters;
        OwnerType = ownerType;
        IsGlobal = isGlobal;
        ReturnType = type.ReturnType;
    }

    public ImmutableArray<TParameter> TypeParameters { get; }
    public ImmutableArray<Parameter> Parameters { get; }
    public Typ ReturnType { get; }
    public Typ? OwnerType { get; }
    public bool IsGlobal { get; }

    [MemberNotNullWhen(true, nameof(OwnerType))]
    public bool IsMemberFunc => OwnerType is not null;
    public new TFun Type => (TFun)base.Type;
    public bool HasTypeParameters => TypeParameters.Length > 0;

    public override string ToString()
    {
        var sb = new StringBuilder();
        if (IsMemberFunc)
        {
            sb.Append($"{OwnerType}.");
        }
        sb.Append(Name);
        if (TypeParameters.Length > 0)
        {
            sb.Append('<');
            sb.Append(string.Join(", ", TypeParameters));
            sb.Append('>');
        }
        return sb.Append('(').AppendJoin(", ", Parameters.Select(p => p.Name)).Append(')').ToString();
    }

    //closureBelongsToThis: if true, the closure is a 1-1 match of the free variables of this function, otherwise whatever is referenced may or may not belong to this function
    // public void MergeFreeVariablesWith(IDictionary<ScopedVariableSymbol, LocalVariable> closure, bool closureBelongsToThis = false)
    // {
    //     foreach (var (v, l) in closure)
    //         if (!FreeVariables.ContainsKey(v) && (closureBelongsToThis || v.BelongsTo != this))
    //             FreeVariables[v] = closureBelongsToThis ? l : new LocalVariableSymbol(l.Name, l.Type, this);
    // }

    public static class Factory
    {
        private static int lambdaID = 0;
        private static readonly TextLocation BUILT_IN_LOCATION = TextLocation.EmptyFile;

        public static Function CreateMain(string name = "wl_main")
         => new(
                new LocatableName(name, BUILT_IN_LOCATION), [], [],
                Typ.Fun(Typ.Void(BUILT_IN_LOCATION), [], BUILT_IN_LOCATION),
                Typ.Void(BUILT_IN_LOCATION)
            );

        public static Function CreateLambda(TextLocation location, ImmutableArray<Parameter> parameters, TFun funcType, Typ returnType)
        {
            var name = new LocatableName($"__#$lambda{lambdaID++}", location);
            return new Function(
                name,
                [],
                parameters,
                funcType,
                returnType,
                isGlobal: false
            );
        }

        public static Function CreateLocalFunction(
            LocatableName nameToken,
            ImmutableArray<TParameter> typeParameters,
            ImmutableArray<Parameter> parameters,
            TFun funcType, Typ returnType)
        => new(nameToken, typeParameters, parameters, funcType, returnType, isGlobal: false);
        
        public static Function CreateBuiltinFunction(string name, Typ returnType, params Span<Parameter> parameters)
        {
            var lname = new LocatableName(name, BUILT_IN_LOCATION);
            var paramss = parameters.ToImmutableArray();
            var funcType = Typ.Fun(returnType, paramss.Select(p => p.Type), BUILT_IN_LOCATION);
            return new(lname, [], parameters.ToImmutableArray(), funcType, isGlobal: true);
        }

        public static Function CreateBuiltinFunctionExtension(
            Typ ownerType, string fname, 
            Typ returnType, Span<TParameter> typeParameters = default,
            params Span<Parameter> parameters)
        {
            var lname = new LocatableName(fname, BUILT_IN_LOCATION);
            var typeParams = typeParameters.ToImmutableArray();
            var paramss = parameters.ToImmutableArray();
            var funcType = Typ.Fun(returnType, paramss.Select(p => p.Type), BUILT_IN_LOCATION);
            return new(lname, typeParams, paramss, funcType, ownerType, isGlobal: true);
        }

    }

}
