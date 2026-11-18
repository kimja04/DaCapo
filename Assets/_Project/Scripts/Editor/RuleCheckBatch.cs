using UnityEditor;
namespace Dacapo.EditorTools
{
    /// <summary>터미널에서 규칙 검사를 한 번에 돌린다: Unity -batchmode -executeMethod Dacapo.EditorTools.RuleCheckBatch.Run</summary>
    public static class RuleCheckBatch
    {
        public static void Run()
        {
            
            FinalePrototype.Prepare();SavedRouteChecks.Run();ItemRulesChecks.Run();FinaleChecks.Run();
            EditorApplication.Exit(0);
        }
    }
}
