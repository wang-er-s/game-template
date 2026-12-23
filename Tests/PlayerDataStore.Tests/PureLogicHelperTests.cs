using System.Collections.Generic;
using System.Collections.Specialized;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public sealed class PureLogicHelperTests
    {
        [Test]
        public void RankAlgorithm_BinaryAndLinearSearch_HandleEmptyBoundariesAndInsertPositions()
        {
            Assert.That(RankAlgorithm.BinarySearchRank(null, 50), Is.EqualTo(1));
            Assert.That(RankAlgorithm.LinearSearchRank(null, 50), Is.EqualTo(1));
            Assert.That(RankAlgorithm.BinarySearchRank(new List<int>(), 50), Is.EqualTo(1));
            Assert.That(RankAlgorithm.LinearSearchRank(new List<int>(), 50), Is.EqualTo(1));

            List<int> scores = new List<int> { 1000, 800, 500, 200, 100 };
            (int Score, int ExpectedRank)[] cases =
            {
                (1200, 1),
                (1000, 1),
                (900, 2),
                (500, 3),
                (250, 4),
                (100, 5),
                (50, 6),
            };

            foreach ((int score, int expectedRank) in cases)
            {
                Assert.That(RankAlgorithm.BinarySearchRank(scores, score), Is.EqualTo(expectedRank), $"Binary score={score}");
                Assert.That(RankAlgorithm.LinearSearchRank(scores, score), Is.EqualTo(expectedRank), $"Linear score={score}");
            }
        }

        [Test]
        public void ModuleDataWatcherComponent_PostCollectionChangedAndWatchers_DispatchExpectedOldAndNewValues()
        {
            const int intEventId = 990101;
            const int boolEventId = 990102;
            Root.Instance.CurrentScene.SceneType = SceneType.Main;

            List<(int OldVal, int NewVal)> intChanges = new List<(int, int)>();
            List<(bool OldVal, bool NewVal)> boolChanges = new List<(bool, bool)>();

            UnRegister unregInt = ModuleDataWatcherComponent.Instance.AddWatch<int>(
                intEventId,
                SceneType.All,
                (_, arg) => intChanges.Add((arg.OldValue, arg.NewValue)));
            UnRegister unregBool = ModuleDataWatcherComponent.Instance.AddWatch<bool>(
                boolEventId,
                SceneType.All,
                (_, arg) => boolChanges.Add((arg.OldValue, arg.NewValue)));

            try
            {
                List<int> items = new List<int> { 1, 2, 3 };
                ModuleDataWatcherComponent.Instance.PostCollectionChanged(items, NotifyCollectionChangedAction.Add, intEventId);
                ModuleDataWatcherComponent.Instance.PostCollectionChanged(items, NotifyCollectionChangedAction.Remove, intEventId);
                ModuleDataWatcherComponent.Instance.PostCollectionChanged(items, NotifyCollectionChangedAction.Reset, intEventId);

                ModuleDataWatcherComponent.Instance.Run(
                    Root.Instance.ActivateScene(),
                    new ModuleDataChange<bool>(boolEventId, false, true));
            }
            finally
            {
                unregInt.Invoke();
                unregBool.Invoke();
            }

            Assert.That(intChanges, Is.EqualTo(new[] { (2, 3), (4, 3), (3, 3) }));
            Assert.That(boolChanges, Is.EqualTo(new[] { (false, true) }));
        }
    }
}
