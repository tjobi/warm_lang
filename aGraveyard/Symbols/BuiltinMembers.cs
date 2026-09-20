namespace WarmLangCompiler.Symbols;

public static class BuiltinMembers
{
    internal static Dictionary<Typ, IList<MemberSymbol>> CreateMembersForBuiltins()
    {
        var members = new Dictionary<Typ, IList<MemberSymbol>>
        {
            [Typ.String]   = StringMembers().ToList(),
            [Typ.List] = ListMembers().ToList(),
        };
        return members;
    }

    private static IEnumerable<MemberSymbol> StringMembers()
    {
        yield return new MemberFieldSymbol("len", Typ.Int, isReadOnly:true, isBuiltin: true);
    }

    private static IEnumerable<MemberSymbol> ListMembers()
    {
        yield return new MemberFieldSymbol("len", Typ.Int, isReadOnly:true, isBuiltin: true);
    }
}