using System;
using System.Collections.Generic;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [Category("Code")]
    public sealed class CheckBRegressionTests
    {
        [Test]
        public void ModuleCatalog_ProvidesAllSixDefaultModules_WithValidRegistrations()
        {
            IReadOnlyList<PlayerDataModuleRegistration> registrations = PlayerDataModuleCatalog.CreateDefaultRegistrations();
            Assert.That(registrations.Count, Is.EqualTo(6));
            Assert.That(() => PlayerDataModuleRules.Validate(registrations), Throws.Nothing);

            int[] expectedOrderedIds = { 0, 1, 2, 4, 5, 3 };
            for (int i = 0; i < expectedOrderedIds.Length; i++)
            {
                PlayerDataModuleRegistration registration = registrations[i];
                Assert.That(registration.ModuleId, Is.EqualTo(expectedOrderedIds[i]));
                Assert.That(registration.ModuleType, Is.Not.Null);
                Assert.That(registration.SchemaVersion, Is.GreaterThan(0));
            }
        }

        [Test]
        public void ObservableList_ThrowingUiListener_StillNotifiesDataChangedAfterMutation()
        {
            ObservableList<int> list = new ObservableList<int>();
            int changed = 0;
            bool throwUi = false;
            list.AddDataChangedListener(() => changed++);
            list.AddListenerWithoutCall((action, item, index) =>
            {
                if (throwUi) throw new InvalidOperationException("ui-list");
            });
            list.Add(3);
            list.Add(1);
            list.Add(2);
            Assert.That(changed, Is.EqualTo(3));

            throwUi = true;
            InvalidOperationException addError = Assert.Throws<InvalidOperationException>(() => list.Add(4));
            Assert.That(addError.Message, Is.EqualTo("ui-list"));
            Assert.That(list.Count, Is.EqualTo(4));
            Assert.That(changed, Is.EqualTo(4));

            // Post-mutation UI callbacks (Remove / Indexer / Clear): mutation completes and DataChanged still fires in finally
            InvalidOperationException removeError = Assert.Throws<InvalidOperationException>(() => list.Remove(4));
            Assert.That(removeError.Message, Is.EqualTo("ui-list"));
            Assert.That(list.Count, Is.EqualTo(3));
            Assert.That(changed, Is.EqualTo(5));

            InvalidOperationException indexerError = Assert.Throws<InvalidOperationException>(() => list[0] = 9);
            Assert.That(indexerError.Message, Is.EqualTo("ui-list"));
            Assert.That(list[0], Is.EqualTo(9));
            Assert.That(changed, Is.EqualTo(6));

            list.Sort();
            Assert.That(list, Is.EqualTo(new[] { 1, 2, 9 }));
            Assert.That(changed, Is.EqualTo(7));

            InvalidOperationException clearError = Assert.Throws<InvalidOperationException>(() => list.Clear());
            Assert.That(clearError.Message, Is.EqualTo("ui-list"));
            Assert.That(list.Count, Is.Zero);
            Assert.That(changed, Is.EqualTo(8));

            throwUi = false;
            list.Add(4);
            list.Add(5);
            Assert.That(changed, Is.EqualTo(10));

            int countDuringRemoveUi = -1;
            int countDuringClearUi = -1;
            list.AddListenerWithoutCall((action, item, index) =>
            {
                if (action == System.Collections.Specialized.NotifyCollectionChangedAction.Remove)
                    countDuringRemoveUi = list.Count;
                if (action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
                    countDuringClearUi = list.Count;
            });
            Assert.That(list.Remove(4), Is.True);
            Assert.That(countDuringRemoveUi, Is.EqualTo(1));
            Assert.That(list.Count, Is.EqualTo(1));
            Assert.That(changed, Is.EqualTo(11));

            list.Clear();
            Assert.That(countDuringClearUi, Is.Zero);
            Assert.That(list.Count, Is.Zero);
            Assert.That(changed, Is.EqualTo(12));
        }

        [Test]
        public void ObservableDictionary_ThrowingUiListener_StillNotifiesDataChangedAfterMutation()
        {
            ObservableDictionary<string, int> dictionary = new ObservableDictionary<string, int>();
            int changed = 0;
            bool throwUi = false;
            dictionary.AddDataChangedListener(() => changed++);
            dictionary.AddListener((action, newItem, oldItem) =>
            {
                if (throwUi) throw new InvalidOperationException("ui-dict");
            });

            dictionary.Add("a", 1);
            Assert.That(changed, Is.EqualTo(1));
            throwUi = true;

            InvalidOperationException addError = Assert.Throws<InvalidOperationException>(() => dictionary.Add("b", 2));
            Assert.That(addError.Message, Is.EqualTo("ui-dict"));
            Assert.That(dictionary.ContainsKey("b"), Is.True);
            Assert.That(changed, Is.EqualTo(2));

            InvalidOperationException indexerError = Assert.Throws<InvalidOperationException>(() => dictionary["a"] = 5);
            Assert.That(indexerError.Message, Is.EqualTo("ui-dict"));
            Assert.That(dictionary["a"], Is.EqualTo(5));
            Assert.That(changed, Is.EqualTo(3));

            InvalidOperationException removeError = Assert.Throws<InvalidOperationException>(() => dictionary.Remove("b"));
            Assert.That(removeError.Message, Is.EqualTo("ui-dict"));
            Assert.That(dictionary.ContainsKey("b"), Is.False);
            Assert.That(changed, Is.EqualTo(4));

            InvalidOperationException clearError = Assert.Throws<InvalidOperationException>(() => dictionary.Clear());
            Assert.That(clearError.Message, Is.EqualTo("ui-dict"));
            Assert.That(dictionary.Count, Is.Zero);
            Assert.That(changed, Is.EqualTo(5));

            Dictionary<string, int> range = new Dictionary<string, int> { { "x", 1 }, { "y", 2 } };
            InvalidOperationException rangeError = Assert.Throws<InvalidOperationException>(() => dictionary.AddRange(range));
            Assert.That(rangeError.Message, Is.EqualTo("ui-dict"));
            Assert.That(dictionary.Count, Is.EqualTo(2));
            Assert.That(changed, Is.EqualTo(6));
        }
    }
}
