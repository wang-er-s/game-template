using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ET.Tests.PlayMode
{
    [TestFixture]
    [Category("Integration")]
    public sealed class WalkthroughEvidencePlayModeTests
    {
        private GameRuntimeTestHost host;
        private bool assertNoRuntimeErrorsOnTearDown = true;
        private readonly List<string> tempDirectoriesToClean = new List<string>();
        private readonly List<string> tempFilesToClean = new List<string>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            bool assertErrors = this.assertNoRuntimeErrorsOnTearDown;
            this.assertNoRuntimeErrorsOnTearDown = true;

            if (this.host != null)
            {
                yield return this.host.DisposeAndCleanAsync(assertNoRuntimeErrors: assertErrors);
                this.host = null;
            }

            for (int i = 0; i < this.tempFilesToClean.Count; i++)
            {
                string filePath = this.tempFilesToClean[i];
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }

            this.tempFilesToClean.Clear();

            for (int i = 0; i < this.tempDirectoriesToClean.Count; i++)
            {
                string dirPath = this.tempDirectoriesToClean[i];
                if (Directory.Exists(dirPath))
                {
                    Directory.Delete(dirPath, true);
                }
            }

            this.tempDirectoriesToClean.Clear();
        }

        [UnityTest]
        public IEnumerator WalkthroughEvidence_BootCaptureLogAndPreserveAfterHostCleanup()
        {
            string tempEvidenceDir = CreateTempEvidenceDir();
            this.host = GameRuntimeTestHost.Create(tempEvidenceDir);

            yield return this.host.BootToGameReady();

            string logPath = this.host.WriteEvidenceLog("walkthrough.log", "stage=GameReady\nstatus=ok");
            Assert.That(File.Exists(logPath), Is.True, "Expected walkthrough.log to be written.");

            yield return this.host.CaptureScreenshot("01-game-ready.png", 10f);

            string pngPath = Path.Combine(tempEvidenceDir, "01-game-ready.png");
            Assert.That(File.Exists(pngPath), Is.True, "Expected captured PNG screenshot to exist.");
            Assert.That(new FileInfo(pngPath).Length, Is.GreaterThan(8), "Expected captured PNG size > 8 bytes.");
            Assert.That(
                GameRuntimeTestHost.IsValidPngFile(pngPath, out string pngReason),
                Is.True,
                $"Expected valid PNG magic header: {pngReason}");

            this.host.FlushAndAssertNoRuntimeErrors();

            string saveDir = this.host.SaveRootDirectory;
            yield return this.host.DisposeAndCleanAsync();
            this.host = null;

            Assert.That(Directory.Exists(saveDir), Is.False, "DisposeAndCleanAsync must clean SaveRootDirectory.");
            Assert.That(File.Exists(logPath), Is.True, "DisposeAndCleanAsync must preserve evidence log.");
            Assert.That(File.Exists(pngPath), Is.True, "DisposeAndCleanAsync must preserve evidence screenshot.");
            Assert.That(
                File.Exists(Path.Combine(tempEvidenceDir, "runtime-errors.log")),
                Is.True,
                "DisposeAndCleanAsync must preserve runtime-errors.log.");
        }

        [Test]
        public void WalkthroughEvidence_BlockedDirectoryFile_FailsFastWithGuidance()
        {
            string blockingFile = Path.Combine(
                Path.GetTempPath(),
                "UnityTemplate_EvidenceBlock_" + Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllText(blockingFile, "occupied");
            this.tempFilesToClean.Add(blockingFile);

            this.host = GameRuntimeTestHost.Create(blockingFile);

            InvalidOperationException logEx = Assert.Throws<InvalidOperationException>(
                () => this.host.WriteEvidenceLog("walkthrough.log", "payload"));
            Assert.That(logEx.Message, Does.Contain(blockingFile));
            Assert.That(logEx.Message, Does.Contain("Why:"));
            Assert.That(logEx.Message, Does.Contain("Fix:"));

            InvalidOperationException shotEx = Assert.Throws<InvalidOperationException>(
                () => this.host.CaptureScreenshot("01-game-ready.png"));
            Assert.That(shotEx.Message, Does.Contain(blockingFile));
            Assert.That(shotEx.Message, Does.Contain("Why:"));
            Assert.That(shotEx.Message, Does.Contain("Fix:"));
        }

        [Test]
        public void WalkthroughEvidence_RuntimeError_FlushesLogAndFailsAssertion()
        {
            this.assertNoRuntimeErrorsOnTearDown = false;
            string tempEvidenceDir = CreateTempEvidenceDir();
            this.host = GameRuntimeTestHost.Create(tempEvidenceDir);

            const string simulatedError = "WalkthroughEvidence_SimulatedRuntimeError";
            LogAssert.Expect(LogType.Error, simulatedError);
            Debug.LogError(simulatedError);

            AssertionException ex = Assert.Throws<AssertionException>(
                () => this.host.FlushAndAssertNoRuntimeErrors("runtime-errors.log"));
            Assert.That(ex.Message, Does.Contain(simulatedError));
            Assert.That(ex.Message, Does.Contain("Why:"));
            Assert.That(ex.Message, Does.Contain("Fix:"));

            string errorLogPath = Path.Combine(tempEvidenceDir, "runtime-errors.log");
            Assert.That(File.Exists(errorLogPath), Is.True, "Expected runtime error log to be flushed before failing.");
            Assert.That(File.ReadAllText(errorLogPath), Does.Contain(simulatedError));
        }

        [UnityTest]
        public IEnumerator WalkthroughEvidence_InvalidPngAndTimeout_FailFastWithGuidance()
        {
            string tempEvidenceDir = CreateTempEvidenceDir();
            string invalidPngPath = Path.Combine(tempEvidenceDir, "corrupt.png");
            File.WriteAllText(invalidPngPath, "NOT_A_VALID_PNG_HEADER_CONTENT");

            Assert.That(GameRuntimeTestHost.IsValidPngFile(invalidPngPath, out string invalidReason), Is.False);
            Assert.That(invalidReason, Is.Not.Null.And.Not.Empty);

            AssertionException invalidEx = null;
            IEnumerator invalidWait = GameRuntimeTestHost.WaitForValidPngFile(invalidPngPath, 0.05f);
            while (true)
            {
                bool moved;
                try
                {
                    moved = invalidWait.MoveNext();
                }
                catch (AssertionException e)
                {
                    invalidEx = e;
                    break;
                }

                if (!moved)
                {
                    break;
                }

                yield return invalidWait.Current;
            }

            Assert.That(invalidEx, Is.Not.Null, "Expected invalid PNG wait to fail via AssertionException.");
            Assert.That(invalidEx.Message, Does.Contain("Why:"));
            Assert.That(invalidEx.Message, Does.Contain("Fix:"));

            string missingPngPath = Path.Combine(tempEvidenceDir, "missing.png");
            AssertionException timeoutEx = null;
            IEnumerator missingWait = GameRuntimeTestHost.WaitForValidPngFile(missingPngPath, 0.05f);
            while (true)
            {
                bool moved;
                try
                {
                    moved = missingWait.MoveNext();
                }
                catch (AssertionException e)
                {
                    timeoutEx = e;
                    break;
                }

                if (!moved)
                {
                    break;
                }

                yield return missingWait.Current;
            }

            Assert.That(timeoutEx, Is.Not.Null, "Expected missing PNG timeout wait to fail via AssertionException.");
            Assert.That(timeoutEx.Message, Does.Contain("Why:"));
            Assert.That(timeoutEx.Message, Does.Contain("Fix:"));
        }

        private string CreateTempEvidenceDir()
        {
            string dir = Path.Combine(
                Path.GetTempPath(),
                "UnityTemplate_EvidenceTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            this.tempDirectoriesToClean.Add(dir);
            return dir;
        }
    }
}
