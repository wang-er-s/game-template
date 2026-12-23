using System;
using System.Collections.Generic;

namespace ET
{
    /// <summary>
    /// 玩家会话启动编排器：负责单机读档、业务模块装配与初始化、TimeWheel 启动、周期补偿、激活存档组件与失败逆序回滚。
    /// 纯 C# 实现，不依赖 UnityEngine 或场景切换逻辑。
    /// </summary>
    public static class PlayerSessionBootstrap
    {
        [StaticField]
        private static HashSet<long> startingRootIds;

        public static ETTask<bool> StartAsync(Scene launchScene)
        {
            return StartAsync(launchScene, PlayerDataModuleCatalog.CreateDefaultRegistrations());
        }

        internal static async ETTask<bool> StartAsync(Scene launchScene, IReadOnlyList<PlayerDataModuleRegistration> registrations)
        {
            if (launchScene == null || launchScene.IsDisposed)
            {
                Log.Error("Launch blocked: Launch scene is missing or disposed.");
                return false;
            }

            Scene root = launchScene.Root();
            if (root == null || root.IsDisposed)
            {
                Log.Error("Launch blocked: Root scene is missing or disposed.");
                return false;
            }

            PlayerSaveComponent saveComp = root.GetComponent<PlayerSaveComponent>();
            if (saveComp == null || saveComp.IsDisposed || string.IsNullOrWhiteSpace(saveComp.SaveDirectory))
            {
                Log.Error("Launch blocked: PlayerSaveComponent is missing, disposed, or missing save directory.");
                return false;
            }

            if (saveComp.IsReady || saveComp.IsQuitting)
            {
                Log.Warning("Launch ignored: PlayerSaveComponent is already ready or quitting.");
                return false;
            }

            if (registrations == null)
            {
                Log.Error("Launch blocked: module registrations are missing.");
                return false;
            }

            long rootInstanceId = root.InstanceId;
            EntityRef<Scene> rootRef = root;
            EntityRef<PlayerSaveComponent> saveCompRef = saveComp;
            EntityRef<Scene> launchSceneRef = launchScene;

            bool IsStartContextValid()
            {
                Scene currentRoot = rootRef;
                PlayerSaveComponent currentSaveComp = saveCompRef;
                Scene currentLaunchScene = launchSceneRef;
                return currentRoot != null &&
                       currentSaveComp != null &&
                       currentLaunchScene != null &&
                       !currentSaveComp.IsQuitting &&
                       !currentSaveComp.IsReady &&
                       ReferenceEquals(currentRoot.GetComponent<PlayerSaveComponent>(), currentSaveComp);
            }

            // 在首次 await 之前按 Root 加锁，防止同一会话并发重入启动。
            if (startingRootIds == null)
            {
                startingRootIds = new HashSet<long>();
            }
            if (!startingRootIds.Add(rootInstanceId))
            {
                Log.Warning("Launch ignored: player session bootstrap is already starting.");
                return false;
            }

            PlayerDataStore loadedStore = null;
            EntityRef<TimeWheelComponent> wheelRef = default;
            bool createdWheel = false;
            bool startedWheel = false;
            bool activated = false;
            List<Type> createdModuleTypes = new List<Type>();
            bool succeeded = false;

            try
            {
                loadedStore = new PlayerDataStore(registrations, saveComp.SaveDirectory);

                PlayerDataLoadResult loadResult = loadedStore.Load();
                if (!loadResult.Succeeded)
                {
                    Log.Error("Launch blocked: " + loadResult.ErrorMessage);
                    return false;
                }

                List<IModule> modules = new List<IModule>(registrations.Count);
                for (int i = 0; i < registrations.Count; i++)
                {
                    Scene currentRoot = rootRef;
                    if (currentRoot == null)
                    {
                        Log.Error("Launch aborted: root scene invalidated before module InitData.");
                        return false;
                    }

                    PlayerDataModuleRegistration registration = registrations[i];
                    Entity entity = currentRoot.AddComponent(registration.ModuleType);
                    if (entity != null)
                    {
                        createdModuleTypes.Add(registration.ModuleType);
                    }

                    if (!(entity is IModule module))
                    {
                        Log.Error("Launch blocked: module " + registration.ModuleType.Name + " does not implement IModule.");
                        return false;
                    }

                    bool initOk = await module.InitData(loadedStore);
                    if (!initOk)
                    {
                        Log.Error("Launch blocked: module " + registration.ModuleId + " (" + registration.ModuleType.Name + ") InitData returned false.");
                        return false;
                    }

                    if (!IsStartContextValid())
                    {
                        Log.Error("Launch aborted: scene or save component invalidated after module InitData.");
                        return false;
                    }

                    modules.Add(module);
                }

                for (int i = 0; i < modules.Count; i++)
                {
                    await modules[i].AfterInitData();
                    if (!IsStartContextValid())
                    {
                        Log.Error("Launch aborted: scene or save component invalidated during AfterInitData.");
                        return false;
                    }
                }

                Scene activeRoot = rootRef;
                PlayerSaveComponent activeSaveComp = saveCompRef;
                if (activeRoot == null || activeSaveComp == null)
                {
                    Log.Error("Launch aborted: root scene or save component invalidated before activation.");
                    return false;
                }

                TimeWheelComponent wheel = activeRoot.GetComponent<TimeWheelComponent>();
                if (wheel == null)
                {
                    wheel = activeRoot.AddComponent<TimeWheelComponent>();
                    createdWheel = true;
                }
                wheelRef = wheel;
                if (wheel == null || !wheel.Start())
                {
                    Log.Error("Launch blocked: TimeWheelComponent failed to start.");
                    return false;
                }
                startedWheel = true;

                // 若 InitData 到 TimeWheel.Start 期间跨越了 UTC 周期边界，放行前对齐一次避免遗漏。
                activeRoot.GetComponent<TaskModule>()?.ApplyCycleIfNeeded(DateTime.UtcNow);

                if (!activeSaveComp.Activate(loadedStore))
                {
                    Log.Error("Launch blocked: PlayerSaveComponent failed to activate.");
                    return false;
                }
                activated = true;

                wheel.AlignNow();
                succeeded = true;
            }
            catch (Exception exception)
            {
                Log.Error("Launch blocked: unexpected exception (" + exception.GetType().Name + "): " + exception.Message);
            }
            finally
            {
                startingRootIds?.Remove(rootInstanceId);

                if (!succeeded)
                {
                    PlayerSaveComponent rollbackSaveComp = saveCompRef;
                    if (activated && rollbackSaveComp != null)
                    {
                        try { rollbackSaveComp.Deactivate(); } catch (Exception) { }
                    }

                    TimeWheelComponent rollbackWheel = wheelRef;
                    if (startedWheel && rollbackWheel != null)
                    {
                        try { rollbackWheel.Stop(); } catch (Exception) { }
                    }

                    Scene rollbackRoot = rootRef;
                    if (createdWheel && rollbackRoot != null)
                    {
                        try { rollbackRoot.RemoveComponent<TimeWheelComponent>(); } catch (Exception) { }
                    }

                    if (rollbackRoot != null)
                    {
                        for (int i = createdModuleTypes.Count - 1; i >= 0; i--)
                        {
                            try
                            {
                                rollbackRoot.RemoveComponent(createdModuleTypes[i]);
                            }
                            catch (Exception removeException)
                            {
                                Log.Error("Launch rollback: failed to remove " + createdModuleTypes[i].Name + ": " + removeException.Message);
                            }
                        }
                    }

                    if (loadedStore != null && !loadedStore.IsDisposed)
                    {
                        loadedStore.Dispose();
                    }
                }
            }

            return succeeded;
        }
    }
}
