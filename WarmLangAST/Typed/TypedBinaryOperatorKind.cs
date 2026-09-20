namespace WarmLangAST.Typed;

public enum TypedBinaryOperatorKind 
{
    Addition, Subtraction, Division, Multiplication, Power,
    Equals, NotEquals, LessThan, LessThanEqual, GreaterThan, GreaterThanEqual,
    LogicAND, LogicOR, 
    
    StringConcat, 
    ListConcat, ListAdd,
    
}