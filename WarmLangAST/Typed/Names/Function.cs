using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public abstract class Function : Variable
{
    public Function(LocatableName name,
                    ImmutableArray<TParameter>? typeParameters,
                    ImmutableArray<Parameter> parameters,
                    TFun type,
                    bool isGlobal = true)
    : base(name, type)
    {
        TypeParameters = typeParameters ?? [];
        Parameters = parameters;
        IsGlobal = isGlobal;
    }

    public ImmutableArray<TParameter> TypeParameters { get; }
    public ImmutableArray<Parameter> Parameters { get; }
    public Typ ReturnType => Type.ReturnType;
    public bool IsGlobal { get; }
    public new TFun Type => (TFun)base.Type;
    public bool HasTypeParameters => TypeParameters.Length > 0;

    public override string ToString()
    {
        var sb = new StringBuilder();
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
         => new StaticFunction(
                new LocatableName(name, BUILT_IN_LOCATION), [], [],
                Typ.Fun(Typ.Void(BUILT_IN_LOCATION), [], BUILT_IN_LOCATION)
            );

        public static Function CreateLambda(TextLocation location, ImmutableArray<Parameter> parameters, TFun funcType, Typ returnType)
        {
            var name = new LocatableName($"__#$lambda{lambdaID++}", location);
            return new StaticFunction(
                name,
                [],
                parameters,
                funcType,
                isGlobal: false
            );
        }

        public static Function Create(
            LocatableName nameToken,
            ImmutableArray<TParameter> typeParameters,
            ImmutableArray<Parameter> parameters,
            TFun funcType,
            Typ? ownerType = null)
        {
            if (ownerType is null) 
                return new StaticFunction(nameToken, typeParameters, parameters, funcType);
            else
                return new ExtensionMethod(nameToken, typeParameters, parameters, funcType, ownerType);
        }

        public static Function CreateLocalFunction(
            LocatableName nameToken,
            ImmutableArray<TParameter> typeParameters,
            ImmutableArray<Parameter> parameters,
            TFun funcType)
        => new StaticFunction(nameToken, typeParameters, parameters, funcType, isGlobal: false);
        
        public static Function CreateBuiltinFunction(string name, Typ returnType, params Span<Parameter> parameters)
        {
            var lname = new LocatableName(name, BUILT_IN_LOCATION);
            var paramss = parameters.ToImmutableArray();
            var funcType = Typ.Fun(returnType, paramss.Select(p => p.Type), BUILT_IN_LOCATION);
            return new StaticFunction(lname, [], parameters.ToImmutableArray(), funcType, isGlobal: true);
        }

        public static ExtensionMethod CreateBuiltinExtensionFunction(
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
