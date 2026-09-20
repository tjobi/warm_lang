using WarmLangAST.Typed;
using WarmLangCompiler.Typed.Lower;

namespace WarmLangCompiler.Lowering.ControlFlow;

internal sealed class BasicBlockBuilder
{
    private readonly List<BasicBlock> _blocks;
    private List<TypedStatement> _currentBlock;
    public BasicBlockBuilder()
    {
        _blocks = new();
        _currentBlock = new();
    }

    public List<BasicBlock> BuildBlocks(TypedBlockStatement body)
    {
        foreach(var stmnt in body.Statements)
        {
            switch(stmnt)
            {
                case TypedGoto:
                case TypedConditionalGoto:
                case TypedReturnStatement:
                {
                    _currentBlock.Add(stmnt);
                    StartBasicBlock();
                } break;
                case TypedLabel:
                {
                    StartBasicBlock();
                    _currentBlock.Add(stmnt);
                } break;
                default:
                {
                    _currentBlock.Add(stmnt);
                } break;
            }
        }
        EndBasicBlock();
        return _blocks;
    }

    private void EndBasicBlock() => StartBasicBlock();

    private void StartBasicBlock()
    {
        if(_currentBlock.Count > 0)
        {
            _blocks.Add(new BasicBlock(_currentBlock));
            _currentBlock = new();
        }
    }
}