using System.Collections.Generic;
public class AOTGenericReferences : UnityEngine.MonoBehaviour
{

	// {{ AOT assemblies
	public static readonly IReadOnlyList<string> PatchedAOTAssemblyList = new List<string>
	{
		"CatJson.dll",
		"DOTween.dll",
		"IngameDebugConsole.Runtime.dll",
		"Nino.Core.dll",
		"System.Core.dll",
		"System.Runtime.CompilerServices.Unsafe.dll",
		"System.dll",
		"Unity.Core.dll",
		"Unity.ThirdParty.dll",
		"UnityEngine.CoreModule.dll",
		"YIUIFramework.dll",
		"YooAsset.dll",
		"mscorlib.dll",
	};
	// }}

	// {{ constraint implement type
	// }} 

	// {{ AOT generic types
	// CatJson.BaseJsonFormatter<object>
	// ET.AEvent<object,ET.AchDataChangedEvent>
	// ET.AEvent<object,ET.BackpackUpdateEvent>
	// ET.AEvent<object,ET.NumbericChange>
	// ET.AEvent<object,ET.PlayerRankChangedEvent>
	// ET.AEvent<object,ET.RankDataChangedEvent>
	// ET.AEvent<object,ET.RankRewardReceivedEvent>
	// ET.AEvent<object,ET.TaskDataChangedEvent>
	// ET.AEvent<object,ET.TimeWheelRefreshEvent>
	// ET.AInvokeHandler<ET.TimerCallback>
	// ET.AInvokeHandler<ET.YIUIInvokeCoroutineLock,object>
	// ET.AInvokeHandler<ET.YIUIInvokeWaitAsync,object>
	// ET.AInvokeHandler<ET.YIUIInvokeWaitFrameAsync,object>
	// ET.Callbackable<object>
	// ET.DictionaryComponent<long,int>
	// ET.DoubleMap<object,int>
	// ET.ETAsyncTaskMethodBuilder<ET.EntityRef<object>>
	// ET.ETAsyncTaskMethodBuilder<byte>
	// ET.ETAsyncTaskMethodBuilder<object>
	// ET.ETTask<ET.EntityRef<object>>
	// ET.ETTask<byte>
	// ET.ETTask<object>
	// ET.EntityRef<object>
	// ET.IAsyncResult<object>
	// ET.IAwake<ET.UnitInitData>
	// ET.IAwake<int,int>
	// ET.IAwake<object,object>
	// ET.IAwake<object>
	// ET.IProgressCallbackable<float,object>
	// ET.IProgressCallbackable<float>
	// ET.IProgressResult<float,object>
	// ET.IProgressResult<float>
	// ET.IYIUIEvent<ET.EventPutTipsView>
	// ET.IYIUIEvent<ET.OnClickChildListEvent>
	// ET.IYIUIEvent<ET.OnClickItemEvent>
	// ET.IYIUIEvent<ET.OnClickParentListEvent>
	// ET.IYIUIOpen<object,object>
	// ET.IYIUIOpen<object>
	// ET.ListComponent<ET.PrefabPoolSystem.DelayDestroyGo>
	// ET.ListComponent<ET.ShowTaskData>
	// ET.ListComponent<System.ValueTuple<int,object>>
	// ET.ListComponent<int>
	// ET.ListComponent<object>
	// ET.ObservableDictionary.<>c__DisplayClass36_0<long,int>
	// ET.ObservableDictionary.<>c__DisplayClass36_0<long,object>
	// ET.ObservableDictionary.<>c__DisplayClass37_0<long,int>
	// ET.ObservableDictionary.<>c__DisplayClass37_0<long,object>
	// ET.ObservableDictionary.<>c__DisplayClass38_0<long,int>
	// ET.ObservableDictionary.<>c__DisplayClass38_0<long,object>
	// ET.ObservableDictionary.<>c__DisplayClass55_0<long,int>
	// ET.ObservableDictionary.<>c__DisplayClass55_0<long,object>
	// ET.ObservableDictionary.<>c__DisplayClass56_0<long,int>
	// ET.ObservableDictionary.<>c__DisplayClass56_0<long,object>
	// ET.ObservableDictionary.<>c__DisplayClass77_0<long,int>
	// ET.ObservableDictionary.<>c__DisplayClass77_0<long,object>
	// ET.ObservableDictionary<long,int>
	// ET.ObservableDictionary<long,object>
	// ET.ObservableList.<>c__DisplayClass67_0<long>
	// ET.ObservableList.<>c__DisplayClass68_0<long>
	// ET.ObservableList.<>c__DisplayClass70_0<long>
	// ET.ObservableList.<>c__DisplayClass71_0<long>
	// ET.ObservableList.<>c__DisplayClass74_0<long>
	// ET.ObservableList.<>c__DisplayClass75_0<long>
	// ET.ObservableList.<>c__DisplayClass79_0<long>
	// ET.ObservableList<long>
	// ET.ObservableProperty.<>c__DisplayClass13_0<float>
	// ET.ObservableProperty.<>c__DisplayClass13_0<object>
	// ET.ObservableProperty.<>c__DisplayClass14_0<float>
	// ET.ObservableProperty.<>c__DisplayClass14_0<object>
	// ET.ObservableProperty.<>c__DisplayClass17_0<float>
	// ET.ObservableProperty.<>c__DisplayClass17_0<object>
	// ET.ObservableProperty.<>c__DisplayClass18_0<float>
	// ET.ObservableProperty.<>c__DisplayClass18_0<object>
	// ET.ObservableProperty<float>
	// ET.ObservableProperty<object>
	// ET.ProgressCallbackable<float,object>
	// ET.ProgressCallbackable<float>
	// ET.ProgressResult<float,object>
	// ET.ProgressResult<float>
	// ET.Singleton<object>
	// ET.StateMachineWrap<ET.AchievementModule.<AfterInitData>d__5>
	// ET.StateMachineWrap<ET.AchievementModule.<InitData>d__4>
	// ET.StateMachineWrap<ET.AfterSceneChanged_Launch.<InitializeAsync>d__0>
	// ET.StateMachineWrap<ET.AfterSceneChanged_Main.<GoToGame>d__1>
	// ET.StateMachineWrap<ET.AfterSceneChanged_Main.<InitializeAsync>d__0>
	// ET.StateMachineWrap<ET.BackpackModule.<AfterInitData>d__14>
	// ET.StateMachineWrap<ET.BackpackModule.<InitData>d__13>
	// ET.StateMachineWrap<ET.Entry.<InitClientAsync>d__4>
	// ET.StateMachineWrap<ET.Entry.<StartAsync>d__2>
	// ET.StateMachineWrap<ET.FakeRankDataProvider.<Initialize>d__3>
	// ET.StateMachineWrap<ET.GameObjectHelper.<Create>d__0>
	// ET.StateMachineWrap<ET.NumericChangeEvent_NotifyWatcher.<Run>d__0>
	// ET.StateMachineWrap<ET.ObjectWaitSystem.<>c__DisplayClass5_0.<<Wait>g__WaitTimeout|0>d<object>>
	// ET.StateMachineWrap<ET.ObjectWaitSystem.<Wait>d__4<object>>
	// ET.StateMachineWrap<ET.ObjectWaitSystem.<Wait>d__5<object>>
	// ET.StateMachineWrap<ET.PlayerModule.<AfterInitData>d__4>
	// ET.StateMachineWrap<ET.PlayerModule.<InitData>d__3>
	// ET.StateMachineWrap<ET.PlayerSessionBootstrap.<StartAsync>d__2>
	// ET.StateMachineWrap<ET.PrefabPoolSystem.<Allocate>d__4>
	// ET.StateMachineWrap<ET.PrefabPoolSystem.<DelayFree>d__3>
	// ET.StateMachineWrap<ET.PrefabPoolSystem.<Instantiate>d__8>
	// ET.StateMachineWrap<ET.RankModule.<AfterInitData>d__8>
	// ET.StateMachineWrap<ET.RankModule.<InitData>d__7>
	// ET.StateMachineWrap<ET.RankModule.<InitializeDataProvider>d__9>
	// ET.StateMachineWrap<ET.RankModule.<SwitchProvider>d__13>
	// ET.StateMachineWrap<ET.ResourcesLoaderComponentSystem.<LoadAllAssets>d__6<object>>
	// ET.StateMachineWrap<ET.ResourcesLoaderComponentSystem.<LoadAsset>d__3<object>>
	// ET.StateMachineWrap<ET.ResourcesLoaderComponentSystem.<LoadScene>d__7>
	// ET.StateMachineWrap<ET.ResourcesLoaderComponentSystem.<loadAssetAsyncProgress>d__5<object>>
	// ET.StateMachineWrap<ET.SceneChangeHelper.<SceneChangeTo>d__0>
	// ET.StateMachineWrap<ET.SignInModule.<AfterInitData>d__9>
	// ET.StateMachineWrap<ET.SignInModule.<InitData>d__4>
	// ET.StateMachineWrap<ET.TaskModule.<AfterInitData>d__8>
	// ET.StateMachineWrap<ET.TaskModule.<InitData>d__7>
	// ET.StateMachineWrap<ET.TimeWheelTaskRefreshEventHandler.<Run>d__0>
	// ET.StateMachineWrap<ET.TipsHelper.<CloseTipsView>d__0>
	// ET.StateMachineWrap<ET.UILoadingPanelComponent.<OnOpen>d__9>
	// ET.StateMachineWrap<ET.UIMessageTipsViewComponent.<ET-IYIUICloseTween-OnCloseTweenStart>d__4>
	// ET.StateMachineWrap<ET.UIMessageTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__2>
	// ET.StateMachineWrap<ET.UIMessageTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__3>
	// ET.StateMachineWrap<ET.UIRedDotPanelComponent.<ET-IYIUIOpen-OnOpen>d__7>
	// ET.StateMachineWrap<ET.UIRedDotPanelOnClickChildListEventSystem.<YIUIEvent>d__0>
	// ET.StateMachineWrap<ET.UIRedDotPanelOnClickItemEventSystem.<YIUIEvent>d__0>
	// ET.StateMachineWrap<ET.UIRedDotPanelOnClickParentListEventSystem.<YIUIEvent>d__0>
	// ET.StateMachineWrap<ET.UITextTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__1>
	// ET.StateMachineWrap<ET.UITextTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__2>
	// ET.StateMachineWrap<ET.UITextTipsViewComponent.<PlayAnimation>d__4>
	// ET.StateMachineWrap<ET.UITipsPanelComponent.<>c__DisplayClass5_0.<<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>b__0>d>
	// ET.StateMachineWrap<ET.UITipsPanelComponent.<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>d__5>
	// ET.StateMachineWrap<ET.UITipsPanelComponent.<OnPutTipsView>d__7>
	// ET.StateMachineWrap<ET.UITipsPanelComponent.<PutTips>d__9>
	// ET.StateMachineWrap<ET.UITipsPanelEventPutTipsViewSystem.<YIUIEvent>d__0>
	// ET.StateMachineWrap<ET.UnitSystem.<LoadViewAsync>d__4>
	// ET.StateMachineWrap<ET.YIUIInvokeCoroutineLockHandler.<Handle>d__0>
	// ET.StateMachineWrap<ET.YIUIInvokeTimerComponentWaitAsyncHandler.<Handle>d__0>
	// ET.StateMachineWrap<ET.YIUIInvokeTimerComponentWaitFrameAsyncHandler.<Handle>d__0>
	// ET.YIUIEventSystem<object,ET.EventPutTipsView>
	// ET.YIUIEventSystem<object,ET.OnClickChildListEvent>
	// ET.YIUIEventSystem<object,ET.OnClickItemEvent>
	// ET.YIUIEventSystem<object,ET.OnClickParentListEvent>
	// Nino.Core.BoxedFormatter<object>
	// Nino.Core.CompilerServices.INinoBodyFormatter<object>
	// Nino.Core.CompilerServices.INinoRawBodyFormatter<object>
	// Nino.Core.INinoFormatter<object>
	// Nino.Core.NestingFormatter<object,Nino.Core.StringFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_AchievementConfigFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_AchievementItemConfigFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<byte,Nino.Core.UnmanagedFormatter<byte>>>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<int,Nino.Core.UnmanagedFormatter<int>>>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,Nino.Core.CachedFormatter<object>>>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_CoinRewardConfigFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_DiamondRewardConfigFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_IAchievementBoolTargetFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_IAchievementIntTargetFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_IAchievementModuleDataTargetFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_IAchievementTargetFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_IRewardConfigFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_OperationParser_OperationSectionFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_PropRewardConfigFormatter>
	// Nino.Core.NestingFormatter<object,NinoGen.ET_TaskConfigFormatter>
	// Nino.Core.NinoFormatterBase<object>
	// Nino.Core.NinoFormatterCache<object>
	// Nino.Core.NinoRecycler<object>
	// Nino.Core.StructFormatter<object,Nino.Core.StringFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_AchievementConfigFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_AchievementItemConfigFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<byte,Nino.Core.UnmanagedFormatter<byte>>>
	// Nino.Core.StructFormatter<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<int,Nino.Core.UnmanagedFormatter<int>>>
	// Nino.Core.StructFormatter<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,Nino.Core.CachedFormatter<object>>>
	// Nino.Core.StructFormatter<object,NinoGen.ET_CoinRewardConfigFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_DiamondRewardConfigFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_IAchievementBoolTargetFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_IAchievementIntTargetFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_IAchievementModuleDataTargetFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_IAchievementTargetFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_IRewardConfigFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_OperationParser_OperationSectionFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_PropRewardConfigFormatter>
	// Nino.Core.StructFormatter<object,NinoGen.ET_TaskConfigFormatter>
	// Nino.Core.StructFormatterBase<object,Nino.Core.StringFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_AchievementConfigFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_AchievementItemConfigFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<byte,Nino.Core.UnmanagedFormatter<byte>>>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<int,Nino.Core.UnmanagedFormatter<int>>>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,Nino.Core.CachedFormatter<object>>>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_CoinRewardConfigFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_DiamondRewardConfigFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_IAchievementBoolTargetFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_IAchievementIntTargetFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_IAchievementModuleDataTargetFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_IAchievementTargetFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_IRewardConfigFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_OperationParser_OperationSectionFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_PropRewardConfigFormatter>
	// Nino.Core.StructFormatterBase<object,NinoGen.ET_TaskConfigFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_AchievementConfigFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_AchievementItemConfigFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<byte,Nino.Core.UnmanagedFormatter<byte>>>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<int,Nino.Core.UnmanagedFormatter<int>>>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,Nino.Core.CachedFormatter<object>>>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_CoinRewardConfigFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_DiamondRewardConfigFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_OperationParser_OperationSectionFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_PropRewardConfigFormatter>
	// Nino.Core.SubtypeHandler<object,NinoGen.ET_TaskConfigFormatter>
	// System.Action<ET.EntityRef<object>>
	// System.Action<ET.NumericWatcherInfo>
	// System.Action<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Action<ET.ShowTaskData>
	// System.Action<ET.UnRegister>
	// System.Action<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Action<System.ValueTuple<int,object>>
	// System.Action<byte>
	// System.Action<float>
	// System.Action<int,System.Collections.Generic.KeyValuePair<long,int>,System.Collections.Generic.KeyValuePair<long,int>>
	// System.Action<int,System.Collections.Generic.KeyValuePair<long,object>,System.Collections.Generic.KeyValuePair<long,object>>
	// System.Action<int,long,int>
	// System.Action<int,object>
	// System.Action<int>
	// System.Action<long,byte>
	// System.Action<long,int>
	// System.Action<long>
	// System.Action<object,ET.EntityRef<object>>
	// System.Action<object,ET.ModuleDataChange<byte>>
	// System.Action<object,ET.ModuleDataChange<int>>
	// System.Action<object,ET.ModuleDataChange<object>>
	// System.Action<object,byte>
	// System.Action<object,int>
	// System.Action<object,object>
	// System.Action<object>
	// System.ArraySegment.Enumerator<byte>
	// System.ArraySegment<byte>
	// System.ByReference<byte>
	// System.Collections.Concurrent.ConcurrentQueue.<Enumerate>d__28<object>
	// System.Collections.Concurrent.ConcurrentQueue.Segment<object>
	// System.Collections.Concurrent.ConcurrentQueue<object>
	// System.Collections.Generic.ArraySortHelper<ET.NumericWatcherInfo>
	// System.Collections.Generic.ArraySortHelper<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.ArraySortHelper<ET.ShowTaskData>
	// System.Collections.Generic.ArraySortHelper<ET.UnRegister>
	// System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.ArraySortHelper<System.ValueTuple<int,object>>
	// System.Collections.Generic.ArraySortHelper<int>
	// System.Collections.Generic.ArraySortHelper<long>
	// System.Collections.Generic.ArraySortHelper<object>
	// System.Collections.Generic.Comparer<ET.NumericWatcherInfo>
	// System.Collections.Generic.Comparer<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.Comparer<ET.ShowTaskData>
	// System.Collections.Generic.Comparer<ET.UnRegister>
	// System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.Comparer<System.ValueTuple<int,object>>
	// System.Collections.Generic.Comparer<int>
	// System.Collections.Generic.Comparer<long>
	// System.Collections.Generic.Comparer<object>
	// System.Collections.Generic.ComparisonComparer<ET.NumericWatcherInfo>
	// System.Collections.Generic.ComparisonComparer<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.ComparisonComparer<ET.ShowTaskData>
	// System.Collections.Generic.ComparisonComparer<ET.UnRegister>
	// System.Collections.Generic.ComparisonComparer<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.ComparisonComparer<System.ValueTuple<int,object>>
	// System.Collections.Generic.ComparisonComparer<int>
	// System.Collections.Generic.ComparisonComparer<long>
	// System.Collections.Generic.ComparisonComparer<object>
	// System.Collections.Generic.Dictionary.Enumerator<int,int>
	// System.Collections.Generic.Dictionary.Enumerator<int,long>
	// System.Collections.Generic.Dictionary.Enumerator<int,object>
	// System.Collections.Generic.Dictionary.Enumerator<long,int>
	// System.Collections.Generic.Dictionary.Enumerator<long,object>
	// System.Collections.Generic.Dictionary.Enumerator<object,float>
	// System.Collections.Generic.Dictionary.Enumerator<object,int>
	// System.Collections.Generic.Dictionary.Enumerator<object,object>
	// System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,int>
	// System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,long>
	// System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,object>
	// System.Collections.Generic.Dictionary.KeyCollection.Enumerator<long,int>
	// System.Collections.Generic.Dictionary.KeyCollection.Enumerator<long,object>
	// System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,float>
	// System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,int>
	// System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,object>
	// System.Collections.Generic.Dictionary.KeyCollection<int,int>
	// System.Collections.Generic.Dictionary.KeyCollection<int,long>
	// System.Collections.Generic.Dictionary.KeyCollection<int,object>
	// System.Collections.Generic.Dictionary.KeyCollection<long,int>
	// System.Collections.Generic.Dictionary.KeyCollection<long,object>
	// System.Collections.Generic.Dictionary.KeyCollection<object,float>
	// System.Collections.Generic.Dictionary.KeyCollection<object,int>
	// System.Collections.Generic.Dictionary.KeyCollection<object,object>
	// System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,int>
	// System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,long>
	// System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,object>
	// System.Collections.Generic.Dictionary.ValueCollection.Enumerator<long,int>
	// System.Collections.Generic.Dictionary.ValueCollection.Enumerator<long,object>
	// System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,float>
	// System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,int>
	// System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,object>
	// System.Collections.Generic.Dictionary.ValueCollection<int,int>
	// System.Collections.Generic.Dictionary.ValueCollection<int,long>
	// System.Collections.Generic.Dictionary.ValueCollection<int,object>
	// System.Collections.Generic.Dictionary.ValueCollection<long,int>
	// System.Collections.Generic.Dictionary.ValueCollection<long,object>
	// System.Collections.Generic.Dictionary.ValueCollection<object,float>
	// System.Collections.Generic.Dictionary.ValueCollection<object,int>
	// System.Collections.Generic.Dictionary.ValueCollection<object,object>
	// System.Collections.Generic.Dictionary<int,int>
	// System.Collections.Generic.Dictionary<int,long>
	// System.Collections.Generic.Dictionary<int,object>
	// System.Collections.Generic.Dictionary<long,int>
	// System.Collections.Generic.Dictionary<long,object>
	// System.Collections.Generic.Dictionary<object,float>
	// System.Collections.Generic.Dictionary<object,int>
	// System.Collections.Generic.Dictionary<object,object>
	// System.Collections.Generic.EqualityComparer<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.EqualityComparer<byte>
	// System.Collections.Generic.EqualityComparer<float>
	// System.Collections.Generic.EqualityComparer<int>
	// System.Collections.Generic.EqualityComparer<long>
	// System.Collections.Generic.EqualityComparer<object>
	// System.Collections.Generic.HashSet.Enumerator<int>
	// System.Collections.Generic.HashSet.Enumerator<long>
	// System.Collections.Generic.HashSet.Enumerator<object>
	// System.Collections.Generic.HashSet<int>
	// System.Collections.Generic.HashSet<long>
	// System.Collections.Generic.HashSet<object>
	// System.Collections.Generic.HashSetEqualityComparer<int>
	// System.Collections.Generic.HashSetEqualityComparer<long>
	// System.Collections.Generic.HashSetEqualityComparer<object>
	// System.Collections.Generic.ICollection<ET.NumericWatcherInfo>
	// System.Collections.Generic.ICollection<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.ICollection<ET.ShowTaskData>
	// System.Collections.Generic.ICollection<ET.UnRegister>
	// System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,int>>
	// System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,long>>
	// System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,object>>
	// System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,int>>
	// System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,float>>
	// System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,int>>
	// System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,object>>
	// System.Collections.Generic.ICollection<System.ValueTuple<int,object>>
	// System.Collections.Generic.ICollection<int>
	// System.Collections.Generic.ICollection<long>
	// System.Collections.Generic.ICollection<object>
	// System.Collections.Generic.IComparer<ET.NumericWatcherInfo>
	// System.Collections.Generic.IComparer<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.IComparer<ET.ShowTaskData>
	// System.Collections.Generic.IComparer<ET.UnRegister>
	// System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.IComparer<System.ValueTuple<int,object>>
	// System.Collections.Generic.IComparer<int>
	// System.Collections.Generic.IComparer<long>
	// System.Collections.Generic.IComparer<object>
	// System.Collections.Generic.IDictionary<long,int>
	// System.Collections.Generic.IDictionary<long,object>
	// System.Collections.Generic.IEnumerable<ET.NumericWatcherInfo>
	// System.Collections.Generic.IEnumerable<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.IEnumerable<ET.ShowTaskData>
	// System.Collections.Generic.IEnumerable<ET.UnRegister>
	// System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,int>>
	// System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,long>>
	// System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,object>>
	// System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,int>>
	// System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,float>>
	// System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,int>>
	// System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>
	// System.Collections.Generic.IEnumerable<System.ValueTuple<int,object>>
	// System.Collections.Generic.IEnumerable<int>
	// System.Collections.Generic.IEnumerable<long>
	// System.Collections.Generic.IEnumerable<object>
	// System.Collections.Generic.IEnumerator<ET.NumericWatcherInfo>
	// System.Collections.Generic.IEnumerator<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.IEnumerator<ET.ShowTaskData>
	// System.Collections.Generic.IEnumerator<ET.UnRegister>
	// System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,int>>
	// System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,long>>
	// System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,object>>
	// System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,int>>
	// System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,float>>
	// System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,int>>
	// System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,object>>
	// System.Collections.Generic.IEnumerator<System.ValueTuple<int,object>>
	// System.Collections.Generic.IEnumerator<int>
	// System.Collections.Generic.IEnumerator<long>
	// System.Collections.Generic.IEnumerator<object>
	// System.Collections.Generic.IEqualityComparer<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.IEqualityComparer<int>
	// System.Collections.Generic.IEqualityComparer<long>
	// System.Collections.Generic.IEqualityComparer<object>
	// System.Collections.Generic.IList<ET.NumericWatcherInfo>
	// System.Collections.Generic.IList<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.IList<ET.ShowTaskData>
	// System.Collections.Generic.IList<ET.UnRegister>
	// System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.IList<System.ValueTuple<int,object>>
	// System.Collections.Generic.IList<int>
	// System.Collections.Generic.IList<long>
	// System.Collections.Generic.IList<object>
	// System.Collections.Generic.IReadOnlyCollection<object>
	// System.Collections.Generic.IReadOnlyDictionary<long,object>
	// System.Collections.Generic.IReadOnlyList<object>
	// System.Collections.Generic.KeyValuePair<int,int>
	// System.Collections.Generic.KeyValuePair<int,long>
	// System.Collections.Generic.KeyValuePair<int,object>
	// System.Collections.Generic.KeyValuePair<long,int>
	// System.Collections.Generic.KeyValuePair<long,object>
	// System.Collections.Generic.KeyValuePair<object,float>
	// System.Collections.Generic.KeyValuePair<object,int>
	// System.Collections.Generic.KeyValuePair<object,object>
	// System.Collections.Generic.List.Enumerator<ET.NumericWatcherInfo>
	// System.Collections.Generic.List.Enumerator<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.List.Enumerator<ET.ShowTaskData>
	// System.Collections.Generic.List.Enumerator<ET.UnRegister>
	// System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.List.Enumerator<System.ValueTuple<int,object>>
	// System.Collections.Generic.List.Enumerator<int>
	// System.Collections.Generic.List.Enumerator<long>
	// System.Collections.Generic.List.Enumerator<object>
	// System.Collections.Generic.List<ET.NumericWatcherInfo>
	// System.Collections.Generic.List<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.List<ET.ShowTaskData>
	// System.Collections.Generic.List<ET.UnRegister>
	// System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.List<System.ValueTuple<int,object>>
	// System.Collections.Generic.List<int>
	// System.Collections.Generic.List<long>
	// System.Collections.Generic.List<object>
	// System.Collections.Generic.ObjectComparer<ET.NumericWatcherInfo>
	// System.Collections.Generic.ObjectComparer<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.Generic.ObjectComparer<ET.ShowTaskData>
	// System.Collections.Generic.ObjectComparer<ET.UnRegister>
	// System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.ObjectComparer<System.ValueTuple<int,object>>
	// System.Collections.Generic.ObjectComparer<int>
	// System.Collections.Generic.ObjectComparer<long>
	// System.Collections.Generic.ObjectComparer<object>
	// System.Collections.Generic.ObjectEqualityComparer<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.ObjectEqualityComparer<byte>
	// System.Collections.Generic.ObjectEqualityComparer<float>
	// System.Collections.Generic.ObjectEqualityComparer<int>
	// System.Collections.Generic.ObjectEqualityComparer<long>
	// System.Collections.Generic.ObjectEqualityComparer<object>
	// System.Collections.Generic.Queue.Enumerator<ET.EntityRef<object>>
	// System.Collections.Generic.Queue.Enumerator<int>
	// System.Collections.Generic.Queue.Enumerator<object>
	// System.Collections.Generic.Queue<ET.EntityRef<object>>
	// System.Collections.Generic.Queue<int>
	// System.Collections.Generic.Queue<object>
	// System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_0<long,object>
	// System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_1<long,object>
	// System.Collections.Generic.SortedDictionary.Enumerator<long,object>
	// System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass5_0<long,object>
	// System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass6_0<long,object>
	// System.Collections.Generic.SortedDictionary.KeyCollection.Enumerator<long,object>
	// System.Collections.Generic.SortedDictionary.KeyCollection<long,object>
	// System.Collections.Generic.SortedDictionary.KeyValuePairComparer<long,object>
	// System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass5_0<long,object>
	// System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass6_0<long,object>
	// System.Collections.Generic.SortedDictionary.ValueCollection.Enumerator<long,object>
	// System.Collections.Generic.SortedDictionary.ValueCollection<long,object>
	// System.Collections.Generic.SortedDictionary<long,object>
	// System.Collections.Generic.SortedSet.<>c__DisplayClass52_0<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSet.<>c__DisplayClass53_0<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSet.<>c__DisplayClass85_0<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSet.<Reverse>d__94<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSet.Enumerator<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSet.Node<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSet.TreeSubSet.<>c__DisplayClass9_0<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSet.TreeSubSet<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSet<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.SortedSetEqualityComparer<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.Stack.Enumerator<ET.EntityRef<object>>
	// System.Collections.Generic.Stack.Enumerator<int>
	// System.Collections.Generic.Stack.Enumerator<object>
	// System.Collections.Generic.Stack<ET.EntityRef<object>>
	// System.Collections.Generic.Stack<int>
	// System.Collections.Generic.Stack<object>
	// System.Collections.Generic.TreeSet<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.Generic.TreeWalkPredicate<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.ObjectModel.ReadOnlyCollection<ET.NumericWatcherInfo>
	// System.Collections.ObjectModel.ReadOnlyCollection<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Collections.ObjectModel.ReadOnlyCollection<ET.ShowTaskData>
	// System.Collections.ObjectModel.ReadOnlyCollection<ET.UnRegister>
	// System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<int,object>>
	// System.Collections.ObjectModel.ReadOnlyCollection<int>
	// System.Collections.ObjectModel.ReadOnlyCollection<long>
	// System.Collections.ObjectModel.ReadOnlyCollection<object>
	// System.Comparison<ET.NumericWatcherInfo>
	// System.Comparison<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Comparison<ET.ShowTaskData>
	// System.Comparison<ET.UnRegister>
	// System.Comparison<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Comparison<System.ValueTuple<int,object>>
	// System.Comparison<int>
	// System.Comparison<long>
	// System.Comparison<object>
	// System.Func<int,object,int>
	// System.Func<long,byte>
	// System.Func<object,int>
	// System.Func<object,long>
	// System.Func<object,object>
	// System.Func<object>
	// System.Linq.IdentityFunction.<>c<object>
	// System.Linq.IdentityFunction<object>
	// System.Nullable<ET.UnRegister>
	// System.Nullable<YIUIFramework.YIUIBindVo>
	// System.Nullable<int>
	// System.Predicate<ET.NumericWatcherInfo>
	// System.Predicate<ET.PrefabPoolSystem.DelayDestroyGo>
	// System.Predicate<ET.ShowTaskData>
	// System.Predicate<ET.UnRegister>
	// System.Predicate<System.Collections.Generic.KeyValuePair<long,object>>
	// System.Predicate<System.ValueTuple<int,object>>
	// System.Predicate<int>
	// System.Predicate<long>
	// System.Predicate<object>
	// System.ReadOnlySpan.Enumerator<byte>
	// System.ReadOnlySpan<byte>
	// System.Span.Enumerator<byte>
	// System.Span<byte>
	// System.ValueTuple<int,object>
	// UnityEngine.Events.InvokableCall<object>
	// UnityEngine.Events.UnityAction<object>
	// UnityEngine.Events.UnityEvent<object>
	// YIUIFramework.BindField<object,object>
	// YIUIFramework.IComponentEvent<object>
	// YIUIFramework.IFieldChangeCb<object>
	// YIUIFramework.ObjAsyncCache<ET.EntityRef<object>>
	// YIUIFramework.ObjCache<object>
	// YIUIFramework.Singleton<object>
	// YIUIFramework.YIUILoopScroll.ListItemRenderer<object,object>
	// YIUIFramework.YIUILoopScroll.OnClickItemEvent<object,object>
	// YIUIFramework.YIUILoopScroll<object,object>
	// }}

	public void RefMethods()
	{
		// object CatJson.JsonParser.ParseJson<object>(string)
		// object DG.Tweening.TweenSettingsExtensions.SetEase<object>(object,DG.Tweening.Ease)
		// object DG.Tweening.TweenSettingsExtensions.SetLoops<object>(object,int,DG.Tweening.LoopType)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<YooAsset.OperationAwaiter,ET.ResourcesLoaderComponentSystem.<LoadScene>d__7>(YooAsset.OperationAwaiter&,ET.ResourcesLoaderComponentSystem.<LoadScene>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.AchievementModule.<AfterInitData>d__5>(object&,ET.AchievementModule.<AfterInitData>d__5&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.AfterSceneChanged_Main.<GoToGame>d__1>(object&,ET.AfterSceneChanged_Main.<GoToGame>d__1&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.BackpackModule.<AfterInitData>d__14>(object&,ET.BackpackModule.<AfterInitData>d__14&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.Entry.<InitClientAsync>d__4>(object&,ET.Entry.<InitClientAsync>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.Entry.<StartAsync>d__2>(object&,ET.Entry.<StartAsync>d__2&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.FakeRankDataProvider.<Initialize>d__3>(object&,ET.FakeRankDataProvider.<Initialize>d__3&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.NumericChangeEvent_NotifyWatcher.<Run>d__0>(object&,ET.NumericChangeEvent_NotifyWatcher.<Run>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.ObjectWaitSystem.<>c__DisplayClass5_0.<<Wait>g__WaitTimeout|0>d<object>>(object&,ET.ObjectWaitSystem.<>c__DisplayClass5_0.<<Wait>g__WaitTimeout|0>d<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.PlayerModule.<AfterInitData>d__4>(object&,ET.PlayerModule.<AfterInitData>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.PrefabPoolSystem.<DelayFree>d__3>(object&,ET.PrefabPoolSystem.<DelayFree>d__3&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.RankModule.<AfterInitData>d__8>(object&,ET.RankModule.<AfterInitData>d__8&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.RankModule.<InitializeDataProvider>d__9>(object&,ET.RankModule.<InitializeDataProvider>d__9&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.RankModule.<SwitchProvider>d__13>(object&,ET.RankModule.<SwitchProvider>d__13&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.ResourcesLoaderComponentSystem.<LoadScene>d__7>(object&,ET.ResourcesLoaderComponentSystem.<LoadScene>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.ResourcesLoaderComponentSystem.<loadAssetAsyncProgress>d__5<object>>(object&,ET.ResourcesLoaderComponentSystem.<loadAssetAsyncProgress>d__5<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.SceneChangeHelper.<SceneChangeTo>d__0>(object&,ET.SceneChangeHelper.<SceneChangeTo>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.SignInModule.<AfterInitData>d__9>(object&,ET.SignInModule.<AfterInitData>d__9&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.TaskModule.<AfterInitData>d__8>(object&,ET.TaskModule.<AfterInitData>d__8&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.TimeWheelTaskRefreshEventHandler.<Run>d__0>(object&,ET.TimeWheelTaskRefreshEventHandler.<Run>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.TipsHelper.<CloseTipsView>d__0>(object&,ET.TipsHelper.<CloseTipsView>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UIMessageTipsViewComponent.<ET-IYIUICloseTween-OnCloseTweenStart>d__4>(object&,ET.UIMessageTipsViewComponent.<ET-IYIUICloseTween-OnCloseTweenStart>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UIMessageTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__3>(object&,ET.UIMessageTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__3&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UIRedDotPanelOnClickChildListEventSystem.<YIUIEvent>d__0>(object&,ET.UIRedDotPanelOnClickChildListEventSystem.<YIUIEvent>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UIRedDotPanelOnClickItemEventSystem.<YIUIEvent>d__0>(object&,ET.UIRedDotPanelOnClickItemEventSystem.<YIUIEvent>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UIRedDotPanelOnClickParentListEventSystem.<YIUIEvent>d__0>(object&,ET.UIRedDotPanelOnClickParentListEventSystem.<YIUIEvent>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UITextTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__2>(object&,ET.UITextTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__2&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UITextTipsViewComponent.<PlayAnimation>d__4>(object&,ET.UITextTipsViewComponent.<PlayAnimation>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UITipsPanelComponent.<OnPutTipsView>d__7>(object&,ET.UITipsPanelComponent.<OnPutTipsView>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.UITipsPanelEventPutTipsViewSystem.<YIUIEvent>d__0>(object&,ET.UITipsPanelEventPutTipsViewSystem.<YIUIEvent>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.YIUIInvokeTimerComponentWaitAsyncHandler.<Handle>d__0>(object&,ET.YIUIInvokeTimerComponentWaitAsyncHandler.<Handle>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.AwaitUnsafeOnCompleted<object,ET.YIUIInvokeTimerComponentWaitFrameAsyncHandler.<Handle>d__0>(object&,ET.YIUIInvokeTimerComponentWaitFrameAsyncHandler.<Handle>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder<ET.EntityRef<object>>.AwaitUnsafeOnCompleted<object,ET.UITipsPanelComponent.<>c__DisplayClass5_0.<<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>b__0>d>(object&,ET.UITipsPanelComponent.<>c__DisplayClass5_0.<<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>b__0>d&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.AchievementModule.<InitData>d__4>(object&,ET.AchievementModule.<InitData>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.AfterSceneChanged_Launch.<InitializeAsync>d__0>(object&,ET.AfterSceneChanged_Launch.<InitializeAsync>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.AfterSceneChanged_Main.<InitializeAsync>d__0>(object&,ET.AfterSceneChanged_Main.<InitializeAsync>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.BackpackModule.<InitData>d__13>(object&,ET.BackpackModule.<InitData>d__13&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.PlayerModule.<InitData>d__3>(object&,ET.PlayerModule.<InitData>d__3&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.PlayerSessionBootstrap.<StartAsync>d__2>(object&,ET.PlayerSessionBootstrap.<StartAsync>d__2&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.RankModule.<InitData>d__7>(object&,ET.RankModule.<InitData>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.SignInModule.<InitData>d__4>(object&,ET.SignInModule.<InitData>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.TaskModule.<InitData>d__7>(object&,ET.TaskModule.<InitData>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.UILoadingPanelComponent.<OnOpen>d__9>(object&,ET.UILoadingPanelComponent.<OnOpen>d__9&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.UIMessageTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__2>(object&,ET.UIMessageTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__2&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.UIRedDotPanelComponent.<ET-IYIUIOpen-OnOpen>d__7>(object&,ET.UIRedDotPanelComponent.<ET-IYIUIOpen-OnOpen>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.UITextTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__1>(object&,ET.UITextTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__1&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.UITipsPanelComponent.<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>d__5>(object&,ET.UITipsPanelComponent.<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>d__5&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.UITipsPanelComponent.<PutTips>d__9>(object&,ET.UITipsPanelComponent.<PutTips>d__9&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.AwaitUnsafeOnCompleted<object,ET.UnitSystem.<LoadViewAsync>d__4>(object&,ET.UnitSystem.<LoadViewAsync>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<YooAsset.OperationAwaiter,ET.ResourcesLoaderComponentSystem.<LoadAllAssets>d__6<object>>(YooAsset.OperationAwaiter&,ET.ResourcesLoaderComponentSystem.<LoadAllAssets>d__6<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<YooAsset.OperationAwaiter,ET.ResourcesLoaderComponentSystem.<LoadAsset>d__3<object>>(YooAsset.OperationAwaiter&,ET.ResourcesLoaderComponentSystem.<LoadAsset>d__3<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<object,ET.GameObjectHelper.<Create>d__0>(object&,ET.GameObjectHelper.<Create>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<object,ET.ObjectWaitSystem.<Wait>d__4<object>>(object&,ET.ObjectWaitSystem.<Wait>d__4<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<object,ET.ObjectWaitSystem.<Wait>d__5<object>>(object&,ET.ObjectWaitSystem.<Wait>d__5<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<object,ET.PrefabPoolSystem.<Allocate>d__4>(object&,ET.PrefabPoolSystem.<Allocate>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<object,ET.PrefabPoolSystem.<Instantiate>d__8>(object&,ET.PrefabPoolSystem.<Instantiate>d__8&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<object,ET.ResourcesLoaderComponentSystem.<LoadAllAssets>d__6<object>>(object&,ET.ResourcesLoaderComponentSystem.<LoadAllAssets>d__6<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<object,ET.ResourcesLoaderComponentSystem.<LoadAsset>d__3<object>>(object&,ET.ResourcesLoaderComponentSystem.<LoadAsset>d__3<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<object,ET.YIUIInvokeCoroutineLockHandler.<Handle>d__0>(object&,ET.YIUIInvokeCoroutineLockHandler.<Handle>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.AchievementModule.<AfterInitData>d__5>(ET.AchievementModule.<AfterInitData>d__5&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.AfterSceneChanged_Main.<GoToGame>d__1>(ET.AfterSceneChanged_Main.<GoToGame>d__1&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.BackpackModule.<AfterInitData>d__14>(ET.BackpackModule.<AfterInitData>d__14&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.Entry.<InitClientAsync>d__4>(ET.Entry.<InitClientAsync>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.Entry.<StartAsync>d__2>(ET.Entry.<StartAsync>d__2&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.FakeRankDataProvider.<Initialize>d__3>(ET.FakeRankDataProvider.<Initialize>d__3&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.NumericChangeEvent_NotifyWatcher.<Run>d__0>(ET.NumericChangeEvent_NotifyWatcher.<Run>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.ObjectWaitSystem.<>c__DisplayClass5_0.<<Wait>g__WaitTimeout|0>d<object>>(ET.ObjectWaitSystem.<>c__DisplayClass5_0.<<Wait>g__WaitTimeout|0>d<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.PlayerModule.<AfterInitData>d__4>(ET.PlayerModule.<AfterInitData>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.PrefabPoolSystem.<DelayFree>d__3>(ET.PrefabPoolSystem.<DelayFree>d__3&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.RankModule.<AfterInitData>d__8>(ET.RankModule.<AfterInitData>d__8&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.RankModule.<InitializeDataProvider>d__9>(ET.RankModule.<InitializeDataProvider>d__9&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.RankModule.<SwitchProvider>d__13>(ET.RankModule.<SwitchProvider>d__13&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.ResourcesLoaderComponentSystem.<LoadScene>d__7>(ET.ResourcesLoaderComponentSystem.<LoadScene>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.ResourcesLoaderComponentSystem.<loadAssetAsyncProgress>d__5<object>>(ET.ResourcesLoaderComponentSystem.<loadAssetAsyncProgress>d__5<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.SceneChangeHelper.<SceneChangeTo>d__0>(ET.SceneChangeHelper.<SceneChangeTo>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.SignInModule.<AfterInitData>d__9>(ET.SignInModule.<AfterInitData>d__9&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.TaskModule.<AfterInitData>d__8>(ET.TaskModule.<AfterInitData>d__8&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.TimeWheelTaskRefreshEventHandler.<Run>d__0>(ET.TimeWheelTaskRefreshEventHandler.<Run>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.TipsHelper.<CloseTipsView>d__0>(ET.TipsHelper.<CloseTipsView>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UIMessageTipsViewComponent.<ET-IYIUICloseTween-OnCloseTweenStart>d__4>(ET.UIMessageTipsViewComponent.<ET-IYIUICloseTween-OnCloseTweenStart>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UIMessageTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__3>(ET.UIMessageTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__3&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UIRedDotPanelOnClickChildListEventSystem.<YIUIEvent>d__0>(ET.UIRedDotPanelOnClickChildListEventSystem.<YIUIEvent>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UIRedDotPanelOnClickItemEventSystem.<YIUIEvent>d__0>(ET.UIRedDotPanelOnClickItemEventSystem.<YIUIEvent>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UIRedDotPanelOnClickParentListEventSystem.<YIUIEvent>d__0>(ET.UIRedDotPanelOnClickParentListEventSystem.<YIUIEvent>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UITextTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__2>(ET.UITextTipsViewComponent.<ET-IYIUIOpenTween-OnOpenTweenStart>d__2&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UITextTipsViewComponent.<PlayAnimation>d__4>(ET.UITextTipsViewComponent.<PlayAnimation>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UITipsPanelComponent.<OnPutTipsView>d__7>(ET.UITipsPanelComponent.<OnPutTipsView>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.UITipsPanelEventPutTipsViewSystem.<YIUIEvent>d__0>(ET.UITipsPanelEventPutTipsViewSystem.<YIUIEvent>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.YIUIEventSystem.<UIEvent>d__20<ET.EventPutTipsView>>(ET.YIUIEventSystem.<UIEvent>d__20<ET.EventPutTipsView>&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.YIUIEventSystem.<UIEvent>d__20<ET.OnClickChildListEvent>>(ET.YIUIEventSystem.<UIEvent>d__20<ET.OnClickChildListEvent>&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.YIUIEventSystem.<UIEvent>d__20<ET.OnClickItemEvent>>(ET.YIUIEventSystem.<UIEvent>d__20<ET.OnClickItemEvent>&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.YIUIEventSystem.<UIEvent>d__20<ET.OnClickParentListEvent>>(ET.YIUIEventSystem.<UIEvent>d__20<ET.OnClickParentListEvent>&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.YIUIInvokeTimerComponentWaitAsyncHandler.<Handle>d__0>(ET.YIUIInvokeTimerComponentWaitAsyncHandler.<Handle>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder.Start<ET.YIUIInvokeTimerComponentWaitFrameAsyncHandler.<Handle>d__0>(ET.YIUIInvokeTimerComponentWaitFrameAsyncHandler.<Handle>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder<ET.EntityRef<object>>.Start<ET.UITipsPanelComponent.<>c__DisplayClass5_0.<<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>b__0>d>(ET.UITipsPanelComponent.<>c__DisplayClass5_0.<<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>b__0>d&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.AchievementModule.<InitData>d__4>(ET.AchievementModule.<InitData>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.AfterSceneChanged_Launch.<InitializeAsync>d__0>(ET.AfterSceneChanged_Launch.<InitializeAsync>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.AfterSceneChanged_Main.<InitializeAsync>d__0>(ET.AfterSceneChanged_Main.<InitializeAsync>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.BackpackModule.<InitData>d__13>(ET.BackpackModule.<InitData>d__13&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.PlayerModule.<InitData>d__3>(ET.PlayerModule.<InitData>d__3&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.PlayerSessionBootstrap.<StartAsync>d__2>(ET.PlayerSessionBootstrap.<StartAsync>d__2&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.RankModule.<InitData>d__7>(ET.RankModule.<InitData>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.SignInModule.<InitData>d__4>(ET.SignInModule.<InitData>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.TaskModule.<InitData>d__7>(ET.TaskModule.<InitData>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.UILoadingPanelComponent.<OnOpen>d__9>(ET.UILoadingPanelComponent.<OnOpen>d__9&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.UIMessageTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__2>(ET.UIMessageTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__2&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.UIRedDotPanelComponent.<ET-IYIUIOpen-OnOpen>d__7>(ET.UIRedDotPanelComponent.<ET-IYIUIOpen-OnOpen>d__7&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.UITextTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__1>(ET.UITextTipsViewComponent.<ET-IYIUIOpen-OnOpen>d__1&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.UITipsPanelComponent.<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>d__5>(ET.UITipsPanelComponent.<ET-IYIUIOpen<System-Type,ET-Entity>-OnOpen>d__5&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.UITipsPanelComponent.<PutTips>d__9>(ET.UITipsPanelComponent.<PutTips>d__9&)
		// System.Void ET.ETAsyncTaskMethodBuilder<byte>.Start<ET.UnitSystem.<LoadViewAsync>d__4>(ET.UnitSystem.<LoadViewAsync>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.Start<ET.GameObjectHelper.<Create>d__0>(ET.GameObjectHelper.<Create>d__0&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.Start<ET.ObjectWaitSystem.<Wait>d__4<object>>(ET.ObjectWaitSystem.<Wait>d__4<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.Start<ET.ObjectWaitSystem.<Wait>d__5<object>>(ET.ObjectWaitSystem.<Wait>d__5<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.Start<ET.PrefabPoolSystem.<Allocate>d__4>(ET.PrefabPoolSystem.<Allocate>d__4&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.Start<ET.PrefabPoolSystem.<Instantiate>d__8>(ET.PrefabPoolSystem.<Instantiate>d__8&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.Start<ET.ResourcesLoaderComponentSystem.<LoadAllAssets>d__6<object>>(ET.ResourcesLoaderComponentSystem.<LoadAllAssets>d__6<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.Start<ET.ResourcesLoaderComponentSystem.<LoadAsset>d__3<object>>(ET.ResourcesLoaderComponentSystem.<LoadAsset>d__3<object>&)
		// System.Void ET.ETAsyncTaskMethodBuilder<object>.Start<ET.YIUIInvokeCoroutineLockHandler.<Handle>d__0>(ET.YIUIInvokeCoroutineLockHandler.<Handle>d__0&)
		// object ET.Entity.AddComponent<object,object>(object,bool)
		// object ET.Entity.AddComponent<object>(bool)
		// object ET.Entity.AddComponentWithId<object,object>(long,object,bool)
		// object ET.Entity.AddComponentWithId<object>(long,bool)
		// object ET.Entity.GetChild<object>(long)
		// object ET.Entity.GetComponent<object>()
		// object ET.Entity.GetParent<object>()
		// System.Void ET.Entity.RemoveComponent<object>()
		// System.Void ET.EntitySystemSingleton.Awake<object>(ET.Entity,object)
		// System.Void ET.EventSystem.Publish<object,ET.AchDataChangedEvent>(object,ET.AchDataChangedEvent)
		// System.Void ET.EventSystem.Publish<object,ET.BackpackUpdateEvent>(object,ET.BackpackUpdateEvent)
		// System.Void ET.EventSystem.Publish<object,ET.NumbericChange>(object,ET.NumbericChange)
		// System.Void ET.EventSystem.Publish<object,ET.PlayerRankChangedEvent>(object,ET.PlayerRankChangedEvent)
		// System.Void ET.EventSystem.Publish<object,ET.RankDataChangedEvent>(object,ET.RankDataChangedEvent)
		// System.Void ET.EventSystem.Publish<object,ET.RankRewardReceivedEvent>(object,ET.RankRewardReceivedEvent)
		// System.Void ET.EventSystem.Publish<object,ET.TaskDataChangedEvent>(object,ET.TaskDataChangedEvent)
		// System.Void ET.EventSystem.Publish<object,ET.TimeWheelRefreshEvent>(object,ET.TimeWheelRefreshEvent)
		// bool ET.IEnumerableExtension.TryAddSingle<long>(System.Collections.Generic.IList<long>,long)
		// bool ET.IEnumerableExtension.TryRemove<long>(System.Collections.Generic.IList<long>,long)
		// object ET.SerializeHelper.Deserialize<object>(byte[])
		// object ET.SerializeHelper.FromJson<object>(string)
		// object ET.World.AddSingleton<object>()
		// ET.ObservableProperty<float> ET.YIUIBindComponent.AllocProperty<float>(float)
		// ET.ObservableProperty<object> ET.YIUIBindComponent.AllocProperty<object>(object)
		// System.Void ET.YIUIBindComponent.Bind<object,object>(object,ET.ObservableProperty<object>,System.Action<object>,System.Func<object,object>)
		// ET.ETTask ET.YIUIEventSystem.UIEvent<ET.EventPutTipsView>(ET.Scene,ET.EventPutTipsView)
		// ET.ETTask ET.YIUIEventSystem.UIEvent<ET.OnClickChildListEvent>(ET.Scene,ET.OnClickChildListEvent)
		// ET.ETTask ET.YIUIEventSystem.UIEvent<ET.OnClickItemEvent>(ET.Scene,ET.OnClickItemEvent)
		// ET.ETTask ET.YIUIEventSystem.UIEvent<ET.OnClickParentListEvent>(ET.Scene,ET.OnClickParentListEvent)
		// object GameObjectExtension.GetOrAddComponent<object>(UnityEngine.GameObject)
		// System.Void IngameDebugConsole.DebugLogConsole.AddCommand<long,int>(string,string,System.Action<long,int>)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_AchievementConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_AchievementItemConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_CoinRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_DiamondRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_PropRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadBody<object,NinoGen.ET_TaskConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExact<object,object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExact<object,object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExact<object,object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExact<object,object,NinoGen.ET_CoinRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExact<object,object,NinoGen.ET_DiamondRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExact<object,object,NinoGen.ET_PropRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExactBody<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExactBody<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExactBody<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExactBody<object,NinoGen.ET_CoinRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExactBody<object,NinoGen.ET_DiamondRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadExactBody<object,NinoGen.ET_PropRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadReplacing<object,object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadReplacing<object,object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadReplacing<object,object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadReplacing<object,object,NinoGen.ET_CoinRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadReplacing<object,object,NinoGen.ET_DiamondRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadReplacing<object,object,NinoGen.ET_PropRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_AchievementConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_AchievementItemConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_CoinRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_DiamondRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_PropRewardConfigFormatter>(Nino.Core.Reader&,object&)
		// System.Void Nino.Core.CompilerServices.NinoObject.ReadTooDeep<object,NinoGen.ET_TaskConfigFormatter>(Nino.Core.Reader&,object&)
		// object& Nino.Core.CompilerServices.NinoObject.SameTypeSlot<object,object>(object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_AchievementConfigFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_AchievementItemConfigFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_CoinRewardConfigFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_DiamondRewardConfigFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_PropRewardConfigFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryReadOwn<object,NinoGen.ET_TaskConfigFormatter>(int,Nino.Core.Reader&,object&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwn<object,NinoGen.ET_AchievementConfigFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwn<object,NinoGen.ET_AchievementItemConfigFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwn<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwn<object,NinoGen.ET_TaskConfigFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwnRaw<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwnRaw<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwnRaw<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwnRaw<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwnRaw<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwnRaw<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.Writer&)
		// bool Nino.Core.CompilerServices.NinoObject.TryWriteOwnRaw<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteBody<object,NinoGen.ET_AchievementConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteBody<object,NinoGen.ET_AchievementItemConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteBody<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteBody<object,NinoGen.ET_TaskConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_AchievementConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_AchievementItemConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteDeep<object,NinoGen.ET_TaskConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRaw<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRaw<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRaw<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRaw<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRaw<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRaw<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRawShallow<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRawShallow<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRawShallow<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRawShallow<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRawShallow<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteExactRawShallow<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteOwnRaw<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteOwnRaw<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteOwnRaw<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteOwnRaw<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteOwnRaw<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteOwnRaw<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteOwnRaw<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteRawWithId<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteRawWithId<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteRawWithId<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteRawWithId<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteRawWithId<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteRawWithId<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteRawWithId<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_AchievementConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_AchievementItemConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoObject.WriteTooDeep<object,NinoGen.ET_TaskConfigFormatter>(object,Nino.Core.Writer&)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_AchievementConfigFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_AchievementItemConfigFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<byte,Nino.Core.UnmanagedFormatter<byte>>>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<int,Nino.Core.UnmanagedFormatter<int>>>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,Nino.Core.CachedFormatter<object>>>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_CoinRewardConfigFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_DiamondRewardConfigFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_PropRewardConfigFormatter>(int)
		// System.Void Nino.Core.CompilerServices.NinoTypes.Register<object,NinoGen.ET_TaskConfigFormatter>(int)
		// bool Nino.Core.CompilerServices.NinoUnsafe.IsReferenceOrContainsReferences<object>()
		// int Nino.Core.CompilerServices.NinoUnsafe.Read<int>(byte&)
		// int Nino.Core.CompilerServices.NinoUnsafe.Read<int>(byte&,int)
		// long Nino.Core.CompilerServices.NinoUnsafe.Read<long>(byte&)
		// long Nino.Core.CompilerServices.NinoUnsafe.Read<long>(byte&,int)
		// object Nino.Core.CompilerServices.NinoUnsafe.Read<object>(byte&)
		// int Nino.Core.CompilerServices.NinoUnsafe.ReadBytes<int>(byte&)
		// long Nino.Core.CompilerServices.NinoUnsafe.ReadBytes<long>(byte&)
		// object Nino.Core.CompilerServices.NinoUnsafe.ReadBytes<object>(byte&)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.Write<byte>(byte&,int,byte)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.Write<int>(byte&,int)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.Write<int>(byte&,int,int)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.Write<long>(byte&,int,long)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.Write<long>(byte&,long)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.WriteBytes<byte>(byte&,byte)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.WriteBytes<int>(byte&,int)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.WriteBytes<long>(byte&,long)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.WriteIn<byte>(byte&,byte&)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.WriteIn<int>(byte&,int&)
		// System.Void Nino.Core.CompilerServices.NinoUnsafe.WriteIn<long>(byte&,long&)
		// System.Void Nino.Core.Internal.NinoUntrusted.Read<object>(System.ReadOnlySpan<byte>,object&)
		// object Nino.Core.Internal.NinoUntrusted.Read<object>(System.ReadOnlySpan<byte>)
		// object Nino.Core.NinoDeserializer.Deserialize<object>(System.ReadOnlySpan<byte>)
		// object Nino.Core.NinoDeserializer.DeserializeFormatted<object>(System.ReadOnlySpan<byte>)
		// object Nino.Core.NinoDeserializer.ReadRaw<object>(System.ReadOnlySpan<byte>)
		// bool Nino.Core.NinoFormatterCache<object>.TryRegister<Nino.Core.StringFormatter>()
		// bool Nino.Core.NinoFormatterCache<object>.TryRegister<NinoGen.ET_IAchievementBoolTargetFormatter>()
		// bool Nino.Core.NinoFormatterCache<object>.TryRegister<NinoGen.ET_IAchievementIntTargetFormatter>()
		// bool Nino.Core.NinoFormatterCache<object>.TryRegister<NinoGen.ET_IAchievementModuleDataTargetFormatter>()
		// bool Nino.Core.NinoFormatterCache<object>.TryRegister<NinoGen.ET_IAchievementTargetFormatter>()
		// bool Nino.Core.NinoFormatterCache<object>.TryRegister<NinoGen.ET_IRewardConfigFormatter>()
		// bool Nino.Core.NinoRaw.IsRead<object>()
		// System.Void Nino.Core.NinoRecycler.Discard<object>(object&)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementConfigFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementItemConfigFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// Nino.Core.NinoReadContext Nino.Core.Reader.DeferBody<object,NinoGen.ET_TaskConfigFormatter>(object,Nino.Core.NinoReadContext,int,int)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementConfigFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementItemConfigFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_CoinRewardConfigFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_DiamondRewardConfigFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_PropRewardConfigFormatter>(object)
		// System.Void Nino.Core.Reader.DeferBody<object,NinoGen.ET_TaskConfigFormatter>(object)
		// int Nino.Core.Reader.UnsafeRead<int>()
		// long Nino.Core.Reader.UnsafeRead<long>()
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementConfigFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementItemConfigFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_CoinRewardConfigFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_DiamondRewardConfigFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_PropRewardConfigFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// Nino.Core.NinoWriteContext Nino.Core.Writer.DeferBody<object,NinoGen.ET_TaskConfigFormatter>(object,Nino.Core.NinoWriteContext,int,int)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementConfigFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementItemConfigFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementModuleDataBoolTargetFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementModuleDataIntTargetFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementModuleDataListTargetFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_AchievementModuleDataTarget_1Formatter<object,object>>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_CoinRewardConfigFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_DiamondRewardConfigFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_OperationParser_OperationSectionFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_PropRewardConfigFormatter>(object)
		// System.Void Nino.Core.Writer.DeferBody<object,NinoGen.ET_TaskConfigFormatter>(object)
		// System.Void Nino.Core.Writer.UnsafeWrite<int>(int)
		// System.Void Nino.Core.Writer.UnsafeWrite<long>(long)
		// object System.Activator.CreateInstance<object>()
		// System.Collections.ObjectModel.ReadOnlyCollection<object> System.Array.AsReadOnly<object>(object[])
		// System.Void System.Array.Resize<byte>(byte[]&,int)
		// System.Void System.Array.Sort<long>(long[])
		// System.Void System.Array.Sort<long>(long[],int,int,System.Collections.Generic.IComparer<long>)
		// bool System.Enum.TryParse<int>(string,bool,int&)
		// bool System.Enum.TryParse<int>(string,int&)
		// System.Collections.Generic.Dictionary<long,object> System.Linq.Enumerable.ToDictionary<object,long,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>,System.Func<object,object>)
		// System.Collections.Generic.Dictionary<long,object> System.Linq.Enumerable.ToDictionary<object,long,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>,System.Func<object,object>,System.Collections.Generic.IEqualityComparer<long>)
		// System.Collections.Generic.Dictionary<long,object> System.Linq.Enumerable.ToDictionary<object,long>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>)
		// System.Span<byte> System.MemoryExtensions.AsSpan<byte>(byte[],int,int)
		// bool System.Runtime.CompilerServices.RuntimeHelpers.IsReferenceOrContainsReferences<object>()
		// byte& System.Runtime.CompilerServices.Unsafe.Add<byte>(byte&,int)
		// System.Threading.Volatile.VolatileObject& System.Runtime.CompilerServices.Unsafe.As<object,System.Threading.Volatile.VolatileObject>(object&)
		// byte& System.Runtime.CompilerServices.Unsafe.As<byte,byte>(byte&)
		// byte& System.Runtime.CompilerServices.Unsafe.As<int,byte>(int&)
		// byte& System.Runtime.CompilerServices.Unsafe.As<long,byte>(long&)
		// byte& System.Runtime.CompilerServices.Unsafe.As<object,byte>(object&)
		// object& System.Runtime.CompilerServices.Unsafe.As<object,object>(object&)
		// byte& System.Runtime.CompilerServices.Unsafe.AsRef<byte>(byte&)
		// int& System.Runtime.CompilerServices.Unsafe.AsRef<int>(int&)
		// long& System.Runtime.CompilerServices.Unsafe.AsRef<long>(long&)
		// int System.Runtime.CompilerServices.Unsafe.ReadUnaligned<int>(byte&)
		// long System.Runtime.CompilerServices.Unsafe.ReadUnaligned<long>(byte&)
		// object System.Runtime.CompilerServices.Unsafe.ReadUnaligned<object>(byte&)
		// int System.Runtime.CompilerServices.Unsafe.SizeOf<byte>()
		// int System.Runtime.CompilerServices.Unsafe.SizeOf<int>()
		// int System.Runtime.CompilerServices.Unsafe.SizeOf<long>()
		// int System.Runtime.CompilerServices.Unsafe.SizeOf<object>()
		// System.Void System.Runtime.CompilerServices.Unsafe.WriteUnaligned<byte>(byte&,byte)
		// System.Void System.Runtime.CompilerServices.Unsafe.WriteUnaligned<int>(byte&,int)
		// System.Void System.Runtime.CompilerServices.Unsafe.WriteUnaligned<long>(byte&,long)
		// byte& System.Runtime.InteropServices.MemoryMarshal.GetReference<byte>(System.ReadOnlySpan<byte>)
		// object UnityEngine.Component.GetComponent<object>()
		// object UnityEngine.GameObject.AddComponent<object>()
		// object UnityEngine.GameObject.GetComponent<object>()
		// System.Void UnityEngine.GameObject.GetComponents<object>(System.Collections.Generic.List<object>)
		// object UnityEngine.Object.Instantiate<object>(object)
		// object YIUIFramework.UIBindComponentTable.FindComponent<object>(string)
		// YooAsset.AllAssetsHandle YooAsset.ResourcePackage.LoadAllAssetsAsync<object>(string,uint)
		// YooAsset.AssetHandle YooAsset.ResourcePackage.LoadAssetAsync<object>(string,uint)
		// YooAsset.AssetHandle YooAsset.ResourcePackage.LoadAssetSync<object>(string)
	}
}