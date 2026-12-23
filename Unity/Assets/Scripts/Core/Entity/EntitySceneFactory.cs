namespace ET
{
    public static class EntitySceneFactory
    {
        public static Scene CreateScene(Entity parent, long id, long instanceId, SceneType sceneType, string name)
        {
            Scene scene = new(id, instanceId, sceneType, name);
            parent?.AddChild(scene);
            return scene;
        }
    }
}