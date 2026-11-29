using FCloud3.Services.Etc;

namespace FCloud3.Services.Test.Etc
{
    [TestClass]
    public class HumanVerificationSettingServiceTest
    {
        private string _dir = "";

        [TestInitialize]
        public void Setup()
        {
            _dir = Path.Combine(Path.GetTempPath(), "fcloud3-hv-setting-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            HumanVerificationSettingService.BaseDir = _dir;
            HumanVerificationSettingService.ResetCache();
        }

        [TestCleanup]
        public void Cleanup()
        {
            HumanVerificationSettingService.BaseDir = "";
            try
            {
                if (Directory.Exists(_dir))
                    Directory.Delete(_dir, true);
            }
            catch
            {
                // 测试清理失败不影响断言结果
            }
        }

        [TestMethod]
        public void DefaultIsEnabled()
        {
            Assert.IsTrue(HumanVerificationSettingService.IsEnabled());
            var setting = HumanVerificationSettingService.Read();
            Assert.IsTrue(setting.Enabled);
        }

        [TestMethod]
        public void SetEnabledPersistsAndReportsOperator()
        {
            Assert.IsTrue(HumanVerificationSettingService.SetEnabled(false, 9, "admin", out string? errmsg));
            Assert.IsNull(errmsg);
            Assert.IsFalse(HumanVerificationSettingService.IsEnabled());

            var setting = HumanVerificationSettingService.Read();
            Assert.IsFalse(setting.Enabled);
            Assert.AreEqual(9, setting.UpdatedBy);
            Assert.AreEqual("admin", setting.UpdatedByName);
            Assert.IsFalse(string.IsNullOrWhiteSpace(setting.Updated));

            Assert.IsTrue(HumanVerificationSettingService.SetEnabled(true, 9, "admin", out errmsg));
            Assert.IsTrue(HumanVerificationSettingService.IsEnabled());
        }

        [TestMethod]
        public void InvalidExistingFileFallsBackToEnabled()
        {
            var path = Path.Combine(_dir, "Data", "HumanVerification", "settings.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{not-json");
            Assert.IsTrue(HumanVerificationSettingService.IsEnabled());
        }
    }
}
