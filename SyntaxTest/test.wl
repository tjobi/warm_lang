//FIXME: Consider the implications of the parsing change.. this also means MyGenericType<int>.myMethod(asd) is no longer valid
//       because MyGenericType<int> is parsed as a FunctionTypeApplication ...
//       maybe it is possible to allow MyGenericType.myMethod(asd) and infer the type arguments from asd?
//       https://github.com/dotnet/roslyn/blob/main/src/Compilers/CSharp/Portable/Parser/LanguageParser.cs#L6146

//TODO: Fix binder to disallow :
//      type Ref<T> = { T value; }
//      but then using it as 'var x = new Ref{};' ...

//TODO: binder creates a failure where 'A' is not convertible to 'A', ... 
//      function apply<A,B>(Func<A,B> f, A a) B { return f(a); }

//TODO: when lifting the lambda, we need to carry over T to the lifted function
//      function getID<T>() Func<T,T> { return (T e) => e; }

//TODO: when creating a closure over a method, we have to carry over the type arguments
//      of the target ... I have disabled code like below - if we can infer all type arguments, then it is okay
//      Box<int> b = new Box<int>{value = 42};
//      var bUpdate = b.updateValue<string>;
//      bUpdate("hi");

// function getID<T>() Func<T,T> { 
//     //return (T e) => e;
//     function inner(T e) T { return e; }
//     return inner;
// }

// function apply<A,B>(Func<A,B> f, A a) B { return f(a); }

// function main () {
//     string number = "234";
//     int x = int("x");  
//     stdWriteLine(string(x)); 
// }

type MyType<T> = { T value;}

type Type2 = {int value;}

// function id<T>(T x) T { return x; }

function get2() int { return 2; }

function main() {
    // var x = new Type2{value = 42};
    return;
}