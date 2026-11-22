using UnityEngine;

namespace Stormfall
{
    public static class GameExit
    {
        public static string Label=>"退出游戏";
        public static void Request()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ToyPlatform.ExitGame();
#else
            Application.Quit();
#endif
        }
    }
}
