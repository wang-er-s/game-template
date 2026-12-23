namespace ET
{
    public static class EntityHelper
    {
        public static Scene Scene(this Entity entity)
        {
            return entity.IScene as Scene;
        }
        
        public static T Scene<T>(this Entity entity) where T: class, IScene 
        {
            return entity.IScene as T;
        }
        
        public static Scene Root(this Entity entity)
        {
            return ET.Root.Instance.Scene;
        }
    }
}