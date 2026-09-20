using WarmLangAST;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using static WarmLangAST.Typs.Typ.WithNoLocation;

namespace WarmLangCompiler.Builtins;

public static class BuiltinTypesWithMembers
{
    internal static Dictionary<Typ, IList<Member>> CreateMembersForBuiltins()
    {
        var members = new Dictionary<Typ, IList<Member>>
        {
            [Int] = [],
            [Bool] = [],
            [TypString] = StringMembers(),
            [List(TypParameter("T"))] = ListMembers(),
            //These are weird:
            [TypVoid] = [],
            [Error] = [],

        };
        return members;
    }

    private static List<Member> StringMembers()
    {
        return [ new MemberField(LocatableName.Dummy("len"), Int, isReadOnly:true, isBuiltin: true) ];
    }

    private static List<Member> ListMembers()
    {
        return [ new MemberField(LocatableName.Dummy("len"), Int, isReadOnly:true, isBuiltin: true) ];
    }
}