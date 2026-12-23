using System;

namespace ET
{
    public static partial class CurrentScenesComponentSystem
    {
        public static Scene CurrentScene(this Scene scene)
        {
            return scene.Root().GetComponent<CurrentScenesComponent>()?.Scene;
        }
    }
}