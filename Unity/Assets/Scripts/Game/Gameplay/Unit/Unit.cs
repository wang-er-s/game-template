using System.Collections.Generic;
#if UNITY_EDITOR
using System.IO;
#endif
using Unity.Mathematics;
using UnityEngine;

namespace ET
{
    [ChildOf()]
    public partial class Unit : Entity, IAwake, IAwake<UnitInitData>, IDestroy
    {
        private enum UnitViewOwnership : byte
        {
            None = 0,
            Pooled = 1,
            Instantiated = 2,
            External = 3,
        }

        private float3 position;

        public float3 Position
        {
            get
            {
                if (this.Transform != null)
                {
                    this.position = this.Transform.position;
                }

                return this.position;
            }
            set
            {
                this.position = value;
                if (this.Transform != null)
                {
                    this.Transform.position = value;
                }
            }
        }

        public float3 Forward
        {
            get => math.mul(this.Rotation, math.forward());
            set => this.Rotation = quaternion.LookRotation(value, math.up());
        }

        private quaternion rotation = quaternion.identity;

        public quaternion Rotation
        {
            get
            {
                if (this.Transform != null)
                {
                    this.rotation = this.Transform.rotation;
                }

                return this.rotation;
            }
            set
            {
                this.rotation = value;
                if (this.Transform != null)
                {
                    this.Transform.rotation = value;
                }
            }
        }

        private float3 scale = new float3(1, 1, 1);

        public float3 Scale
        {
            get
            {
                if (this.Transform != null)
                {
                    this.scale = this.Transform.localScale;
                }

                return this.scale;
            }
            set
            {
                this.scale = value;
                if (this.Transform != null)
                {
                    this.Transform.localScale = value;
                }
            }
        }

        public Transform Transform { get; private set; }

        public GameObject GameObject => this.Transform != null ? this.Transform.gameObject : null;

        public bool IsViewReady => this.Transform != null;

        private UnitViewOwnership viewOwnership;
        private EntityRef<PrefabPool> prefabPoolRef;
        private ulong loadVersion;
        private bool isLoading;
        private List<ETTask<bool>> loadWaiters;

        protected override string ViewName
        {
            get
            {
                if (this.Transform != null)
                {
                    return $"{this.Transform.name} ({this.Id})";
                }

                return $"{this.GetType().FullName} ({this.Id})";
            }
        }

        void IAwake.Awake()
        {
            this.ResetState();
        }

        void IAwake<UnitInitData>.Awake(UnitInitData initData)
        {
            this.ResetState();
            if (initData.ExistingTransform != null)
            {
                this.BindExternalTransform(initData.ExistingTransform);
                return;
            }

            if (!string.IsNullOrEmpty(initData.Prefab))
            {
                this.LoadViewAsync(initData).NoContext();
            }
        }

        void IDestroy.Destroy()
        {
            this.DestroyGameObject();
            this.position = float3.zero;
            this.rotation = quaternion.identity;
            this.scale = new float3(1, 1, 1);
        }

        public async ETTask<bool> LoadViewAsync(UnitInitData data)
        {
            if (this.IsDisposed)
            {
                return false;
            }

            ulong version = ++this.loadVersion;
            this.isLoading = false;
            this.ReleaseCurrentView();
            this.ResolveWaiters(false);

            if (this.IsDisposed || this.loadVersion != version)
            {
                return false;
            }

            if (data.ExistingTransform != null)
            {
                this.BindExternalTransform(data.ExistingTransform);
                return !this.IsDisposed && this.loadVersion == version && this.Transform != null;
            }

            if (string.IsNullOrEmpty(data.Prefab))
            {
                return false;
            }

            if (ReferenceEquals(data.Parent, this))
            {
                Log.Error($"Unit.LoadViewAsync failed: parent cannot be self Unit({this.Id})");
                return false;
            }

            bool hadParent = data.Parent != null;
            if (hadParent && data.Parent.IsDisposed)
            {
                return false;
            }

            Scene scene = this.Scene();
            if (scene == null)
            {
                return false;
            }

            bool fromPool = data.FromPool;
            EntityRef<Unit> selfRef = this;
            EntityRef<Scene> sceneRef = scene;
            EntityRef<Unit> parentRef = data.Parent;
            EntityRef<PrefabPool> poolRef = default;
            EntityRef<ResourcesLoaderComponent> loaderRef = default;

            if (fromPool)
            {
                PrefabPool pool = scene.GetComponent<PrefabPool>();
                if (pool == null)
                {
                    Log.Error($"Unit.LoadViewAsync failed: PrefabPool missing on scene {scene.Name}");
                    return false;
                }

                poolRef = pool;
            }
            else
            {
                ResourcesLoaderComponent loader = scene.GetComponent<ResourcesLoaderComponent>();
                if (loader == null)
                {
                    Log.Error($"Unit.LoadViewAsync failed: ResourcesLoaderComponent missing on scene {scene.Name}");
                    return false;
                }

                loaderRef = loader;
            }

            this.isLoading = true;
            GameObject loadedGo = null;
            bool succeeded = false;

            try
            {
                if (fromPool)
                {
                    PrefabPool pool = poolRef;
                    loadedGo = await pool.Allocate(data.Prefab);
                }
                else
                {
                    ResourcesLoaderComponent loader = loaderRef;
                    GameObject prefab = await loader.LoadAsset<GameObject>(data.Prefab);
                    Unit currentAfterAsset = selfRef;
                    if (prefab == null || currentAfterAsset == null || currentAfterAsset.loadVersion != version ||
                        (Scene)sceneRef == null || (ResourcesLoaderComponent)loaderRef == null)
                    {
                        return false;
                    }

                    loadedGo = UnityEngine.Object.Instantiate(prefab);
                }

                if (loadedGo == null)
                {
                    return false;
                }

                Unit current = selfRef;
                if (current == null || current.loadVersion != version || (Scene)sceneRef == null)
                {
                    return false;
                }

                Transform hangPoint = null;
                if (hadParent)
                {
                    Unit parent = parentRef;
                    if (parent == null)
                    {
                        return false;
                    }

                    bool parentReady = await parent.WaitLoaded();
                    current = selfRef;
                    parent = parentRef;
                    if (current == null || current.loadVersion != version || (Scene)sceneRef == null)
                    {
                        return false;
                    }

                    if (!parentReady || parent == null || parent.Transform == null)
                    {
                        return false;
                    }

                    hangPoint = string.IsNullOrEmpty(data.ParentHangPoint)
                        ? parent.Transform
                        : parent.Transform.Find(data.ParentHangPoint);
                    if (hangPoint == null)
                    {
                        Log.Error($"Unit.LoadViewAsync failed: hangPoint '{data.ParentHangPoint}' not found on parent Unit({parent.Id})");
                        return false;
                    }
                }

                Transform t = loadedGo.transform;
                if (hadParent && data.IsSetParentTransform)
                {
                    t.SetParent(hangPoint, false);
                    t.localPosition = Vector3.zero;
                    t.localRotation = Quaternion.identity;
                    t.localScale = current.scale;
                    current.position = t.position;
                    current.rotation = t.rotation;
                }
                else
                {
                    Transform unitRoot = current.Root()?.GetComponent<GlobalComponent>()?.Unit;
                    t.SetParent(unitRoot, false);
                    // IsSetParentTransform=false 时挂在全局 Unit 根下，未显式设置非零坐标则对齐挂点世界坐标
                    if (hadParent && !math.any(current.position != float3.zero))
                    {
                        current.position = hangPoint.position;
                    }

                    t.position = current.position;
                    t.rotation = current.rotation;
                    t.localScale = current.scale;
                }

                current.viewOwnership = fromPool ? UnitViewOwnership.Pooled : UnitViewOwnership.Instantiated;
                current.prefabPoolRef = fromPool ? poolRef : default;
                current.Transform = t;

                GameObject boundGo = loadedGo;
                loadedGo = null;
                current.BindViewComponents(boundGo, data.Prefab, true);
                succeeded = !current.IsDisposed && current.loadVersion == version && current.Transform != null;
                return succeeded;
            }
            finally
            {
                if (loadedGo != null)
                {
                    ReleaseUnboundGo(loadedGo, fromPool, poolRef);
                }

                Unit current = selfRef;
                if (current != null && current.loadVersion == version)
                {
                    current.isLoading = false;
                    current.ResolveWaiters(succeeded);
                }
            }
        }

        public ETTask<bool> WaitLoaded()
        {
            if (this.IsDisposed)
            {
                return CreateCompletedTask(false);
            }

            if (!this.isLoading)
            {
                return CreateCompletedTask(this.IsViewReady);
            }

            // 每个调用方分配独立非池化 ETTask，避免多调用方共享同一池化实例导致二次 await 回收异常
            ETTask<bool> waiter = ETTask<bool>.Create(false);
            this.loadWaiters ??= new List<ETTask<bool>>();
            this.loadWaiters.Add(waiter);
            return waiter;
        }

        public void DestroyGameObject()
        {
            ++this.loadVersion;
            this.isLoading = false;
            this.ReleaseCurrentView();
            this.ResolveWaiters(false);
        }

        public void RemoveTarget()
        {
            GameObject go = this.GameObject;
            if (go == null)
            {
                return;
            }

            Collider2D collider2D = go.GetComponent<Collider2D>();
            if (collider2D != null)
            {
                collider2D.enabled = false;
            }
        }

        private void ResetState()
        {
            this.position = float3.zero;
            this.rotation = quaternion.identity;
            this.scale = new float3(1, 1, 1);
            this.Transform = null;
            this.viewOwnership = UnitViewOwnership.None;
            this.prefabPoolRef = default;
            this.isLoading = false;
            this.loadWaiters = null;
            ++this.loadVersion;
        }

        private void BindExternalTransform(Transform existingTransform)
        {
            this.Transform = existingTransform;
            this.viewOwnership = UnitViewOwnership.External;
            this.prefabPoolRef = default;
            this.position = existingTransform.position;
            this.rotation = existingTransform.rotation;
            this.scale = existingTransform.localScale;
            this.BindViewComponents(existingTransform.gameObject, null, false);
        }

        private void BindViewComponents(GameObject go, string prefab, bool activate)
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(prefab))
            {
                go.name = $"{Path.GetFileNameWithoutExtension(prefab)}-{this.Id}";
            }
#endif
            go.GetOrAddComponent<GoConnectedUnitId>().SetUnitId(this.Id);

            TriggerComponent trigger = this.GetComponent<TriggerComponent>();
            if (trigger != null)
            {
                go.GetOrAddComponent<TriggerListener>().Init(trigger);
            }

            if (activate)
            {
                go.SetActive(true);
            }

            if (!this.IsDisposed && this.Transform != null)
            {
                AnimatorComponent animator = this.GetComponent<AnimatorComponent>();
                if (animator != null)
                {
                    animator.BindAnimator();
                }
            }
        }

        private void ReleaseCurrentView()
        {
            Transform transform = this.Transform;
            UnitViewOwnership ownership = this.viewOwnership;
            EntityRef<PrefabPool> poolRef = this.prefabPoolRef;

            this.Transform = null;
            this.viewOwnership = UnitViewOwnership.None;
            this.prefabPoolRef = default;

            if (!this.IsDisposed)
            {
                AnimatorComponent animator = this.GetComponent<AnimatorComponent>();
                if (animator != null)
                {
                    animator.BindAnimator();
                }
            }

            if (transform == null)
            {
                return;
            }

            GameObject go = transform.gameObject;
            if (ownership == UnitViewOwnership.External)
            {
                GoConnectedUnitId connected = go.GetComponent<GoConnectedUnitId>();
                if (connected != null)
                {
                    connected.SetUnitId(0);
                }

                TriggerListener triggerListener = go.GetComponent<TriggerListener>();
                if (triggerListener != null)
                {
                    triggerListener.OnGoDestroy();
                }

                return;
            }

            List<IGameObjectDestroy> destroyListeners = new List<IGameObjectDestroy>();
            go.GetComponents(destroyListeners);
            for (int i = 0; i < destroyListeners.Count; i++)
            {
                destroyListeners[i].OnGoDestroy();
            }

            GoConnectedUnitId connectedId = go.GetComponent<GoConnectedUnitId>();
            if (connectedId != null)
            {
                connectedId.SetUnitId(0);
            }

            Collider2D collider2D = go.GetComponent<Collider2D>();
            if (collider2D != null)
            {
                collider2D.enabled = true;
            }

            if (ownership == UnitViewOwnership.Pooled)
            {
                PrefabPool pool = poolRef;
                if (pool != null)
                {
                    pool.Free(go);
                }
                else
                {
                    UnityEngine.Object.Destroy(go);
                }
            }
            else if (ownership == UnitViewOwnership.Instantiated)
            {
                UnityEngine.Object.Destroy(go);
            }
        }

        private static void ReleaseUnboundGo(GameObject go, bool fromPool, EntityRef<PrefabPool> poolRef)
        {
            if (go == null)
            {
                return;
            }

            if (fromPool)
            {
                PrefabPool pool = poolRef;
                if (pool != null)
                {
                    pool.Free(go);
                    return;
                }
            }

            UnityEngine.Object.Destroy(go);
        }

        private static ETTask<bool> CreateCompletedTask(bool result)
        {
            ETTask<bool> task = ETTask<bool>.Create(false);
            task.SetResult(result);
            return task;
        }

        private void ResolveWaiters(bool result)
        {
            List<ETTask<bool>> waiters = this.loadWaiters;
            if (waiters == null || waiters.Count == 0)
            {
                return;
            }

            // 先脱离字段再逐个唤醒，防止回调重入修改列表或重复 SetResult
            this.loadWaiters = null;
            for (int i = 0; i < waiters.Count; i++)
            {
                waiters[i].SetResult(result);
            }

            waiters.Clear();
        }
    }
}
