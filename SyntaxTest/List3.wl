function makeArr(int start, int size, int step) int[]
{
    function inner(int i, int cur, int[] res) int[]
    {
        stdWriteLine("(" + string(i) + ") " + string(size));
        if i < size {
            int next = cur + step;
            stdWriteLine("(" + string(i) + ") Arr: " + string(res));
            return inner(i+1, next, res :: next);
// Creates the following IL for closure:
//      IL_006e: newobj System.Void Program/#closure_inner::.ctor()
//      IL_0073: dup
//      IL_0074: stloc.0
//      IL_0075: dup
//      IL_0076: ldarg.2    <--- this is totally wrong! arg2 is 'cur'...
//                               it is somehow using same variable symbol as makeArr...
//      IL_0077: stfld System.Int32 Program/#closure_inner::size
//      IL_007c: dup
//      IL_007d: ldarg.3
//      IL_007e: stfld System.Int32 Program/#closure_inner::step
        } 
        return res;
    }
    return inner(0,start,[]);
}

function main () 
{
    // [2, 4, 6, 8, 10, 12, 14, 16, 18, 20]
    var arr = makeArr(0,10,2);
    stdWriteLine(string(arr));
}