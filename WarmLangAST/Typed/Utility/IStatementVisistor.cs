using WarmLangCompiler.Typed.Lower;

namespace WarmLangAST.Typed.Utility;

public interface ITypedVisitor<T>
{
    // Statements
    T VisitTypedBlockStatement(TypedBlockStatement block);
    T VisitTypedVarDeclaration(TypedVarDeclaration varDecl);
    T VisitTypedFunctionDeclaration(TypedFunctionDeclaration funcDecl);
    T VisitTypedIfStatement(TypedIfStatement ifStmt);
    T VisitTypedWhileStatement(TypedWhileStatement whileStmt);
    T VisitTypedReturnStatement(TypedReturnStatement returnStmt);
    T VisitTypedExprStatement(TypedExprStatement expression);
    T VisitTypedErrorStatement(TypedErrorStatement errorStmt);
    T VisitTypedConditionalGoto(TypedConditionalGoto conditionalGotoStmt);
    T VisitTypedGoto(TypedGoto gotoStmt);
    T VisitTypedLabel(TypedLabel labelStmt);


    // Expressions
    T VisitTypedCallExpression(TypedCallExpression callExpr);
    T VisitTypedAccessExpression(TypedAccessExpression accessExpr);
    T VisitTypedUnaryExpression(TypedUnaryExpression unaryExpr);
    T VisitTypedBinaryExpression(TypedBinaryExpression binaryExpr);
    T VisitTypedListInitExpression(TypedListExpression listInitExpr);
    T VisitTypedConstExpression(TypedConstantExpression constExpr);
    T VisitTypedAssignmentExpression(TypedAssignmentExpression assignmentExpr);
    T VisitTypedObjectInitExpression(TypedObjectInitExpression objectInitExpr);
    T VisitTypedFuncTypeApplication(TypedFuncTypeApplication funcTypeApp);
    T VisitTypedLambdaExpression(TypedLambdaExpression lambdaExpr);
    T VisitTypedErrorExpression(TypedErrorExpression errorExpr);
}