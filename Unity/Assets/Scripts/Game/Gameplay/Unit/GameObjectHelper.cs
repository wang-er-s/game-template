using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ET
{
    public static class GameObjectHelper
    {
        public static async ETTask<GameObject> Create(Scene scene, string prefabPath, Transform parent, string parentHangPoint, bool fromPool,
        bool isSetParentTransform)
        {
            GameObject result = null;
            EntityRef<Scene> sceneRef = scene;
            EntityRef<PrefabPool> poolRef = scene.GetComponent<PrefabPool>();
            bool hadParent = parent != null;
            if (fromPool)
            {
                PrefabPool prefabPool = poolRef;
                var go = await prefabPool.Allocate(prefabPath);
                if (go == null) return null;
                prefabPool = poolRef;
                if (prefabPool == null || (Scene)sceneRef == null || (hadParent && parent == null))
                {
                    if (prefabPool != null) prefabPool.Free(go);
                    else Object.Destroy(go);
                    return null;
                }

                result = go;
            }
            else
            {
                var res = scene.GetComponent<ResourcesLoaderComponent>();
                EntityRef<ResourcesLoaderComponent> loaderRef = res;
                var go = await res.LoadAsset<GameObject>(prefabPath);
                if (go == null || (ResourcesLoaderComponent)loaderRef == null || (Scene)sceneRef == null ||
                    (hadParent && parent == null)) return null;

                result = Object.Instantiate(go);
            }

            if (result == null) return null;
            Transform hangPoint = null;
            if (parent != null)
            {
                hangPoint = parentHangPoint.IsNullOrEmpty() ? parent : parent.Find(parentHangPoint);
            }
            else
            {
                hangPoint = parentHangPoint.IsNullOrEmpty() ? null : GameObject.Find(parentHangPoint).transform;
            }

            if (isSetParentTransform)
            {
                result.transform.SetParent(hangPoint);
                result.transform.localPosition = Vector3.zero;
            }
            else
            {
                if (hangPoint != null)
                {
                    result.transform.position = hangPoint.position;
                }
            }

            return result;
        }

        public static void Destroy(Scene scene, GameObject game, bool isFromPool)
        {
            if (isFromPool)
            {
                scene.GetComponent<PrefabPool>().Free(game);
            }
            else
            {
                Object.Destroy(game);
            }
        }

        public static T Get<T>(this GameObject gameObject, string key) where T : class
        {
            try
            {
                return gameObject.GetComponent<ReferenceCollector>().Get<T>(key);
            }
            catch (Exception e)
            {
                throw new Exception($"获取{gameObject.name}的ReferenceCollector key失败, key: {key}", e);
            }
        }
    }
}