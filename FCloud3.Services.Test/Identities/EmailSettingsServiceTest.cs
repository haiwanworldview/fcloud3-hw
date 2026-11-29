using System.Text;
using FCloud3.Services.Ai;
using FCloud3.Services.Identities;
using Microsoft.Extensions.Configuration;

namespace FCloud3.Services.Test.Identities
{
    [TestClass]
    public class EmailSettingsServiceTest
    {
        private string _dir = "";

        [TestInitialize]
        public void Setup()
        {
            _dir = Path.Combine(Path.GetTempPath(), "fcloud3-email-setting-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            EmailSettingsService.BaseDir = _dir;
        }

        [TestCleanup]
        public void Cleanup()
        {
            EmailSettingsService.BaseDir = "";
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

        private static EmailSettingsService CreateService(bool enabled, string password = "")
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Email:Enabled"] = enabled.ToString(),
                ["Email:SmtpHost"] = "smtp.sina.com",
                ["Email:SmtpPort"] = "587",
                ["Email:EnableSsl"] = "true",
                ["Email:UserName"] = "sender@sina.com",
                ["Email:Password"] = password,
                ["Email:FromAddress"] = "sender@sina.com",
                ["Email:FromDisplayName"] = "海岏团队"
            }).Build();
            return new EmailSettingsService(config, new FakeEncryption());
        }

        [TestMethod]
        public void FallsBackToConfigWhenRuntimeFileMissing()
        {
            var service = CreateService(true, "config-code");
            var view = service.GetView();
            Assert.AreEqual("config", view.Source);
            Assert.IsTrue(view.Enabled);
            Assert.AreEqual("smtp.sina.com", view.SmtpHost);
            Assert.AreEqual("sender@sina.com", view.UserName);
            Assert.IsTrue(view.PasswordSet);
        }

        [TestMethod]
        public void SavePersistsEncryptedPasswordAndTakesEffect()
        {
            var service = CreateService(false);
            var input = new EmailSettingsService.SaveInput
            {
                Enabled = true,
                SmtpHost = "smtp.sina.com",
                SmtpPort = 587,
                EnableSsl = true,
                UserName = "sender@sina.com",
                FromAddress = "sender@sina.com",
                FromDisplayName = "海岏团队"
            };
            Assert.IsTrue(service.Save(input, "auth-code-123456", 9, "admin", out string? errmsg));
            Assert.IsNull(errmsg);

            var path = Path.Combine(_dir, "Data", "EmailSettings", "settings.json");
            var json = File.ReadAllText(path);
            Assert.IsTrue(json.Contains("enc:"));
            Assert.IsFalse(json.Contains("auth-code-123456"));

            var effective = service.GetEffective();
            Assert.AreEqual("admin", effective.Source);
            Assert.IsTrue(effective.IsConfigured);
            Assert.AreEqual("auth-code-123456", effective.Password);
        }

        [TestMethod]
        public void BlankPasswordKeepsExistingPassword()
        {
            var service = CreateService(false);
            var input = new EmailSettingsService.SaveInput
            {
                Enabled = true,
                SmtpHost = "smtp.sina.com",
                SmtpPort = 587,
                EnableSsl = true,
                UserName = "sender@sina.com",
                FromAddress = "sender@sina.com",
                FromDisplayName = "海岏团队"
            };
            Assert.IsTrue(service.Save(input, "auth-code-123456", 9, "admin", out _));

            Assert.IsTrue(service.Save(input, "", 9, "admin", out string? errmsg));
            Assert.IsNull(errmsg);
            Assert.AreEqual("auth-code-123456", service.GetEffective().Password);
        }

        [TestMethod]
        public void EnabledWithoutRequiredFieldsFails()
        {
            var service = CreateService(false);
            var input = new EmailSettingsService.SaveInput
            {
                Enabled = true,
                SmtpHost = "",
                SmtpPort = 587,
                EnableSsl = true,
                UserName = "sender@sina.com",
                FromAddress = "sender@sina.com"
            };
            Assert.IsFalse(service.Save(input, "auth-code-123456", 9, "admin", out string? errmsg));
            StringAssert.Contains(errmsg ?? "", "SMTP 服务器");
        }

        private class FakeEncryption : IAiApiKeyEncryption
        {
            private const string Prefix = "enc:";

            public string Encrypt(string? plainText)
            {
                if (string.IsNullOrEmpty(plainText))
                    return "";
                return Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(plainText));
            }

            public string Decrypt(string? cipherText)
            {
                if (string.IsNullOrEmpty(cipherText) || !IsEncrypted(cipherText))
                    return cipherText ?? "";
                return Encoding.UTF8.GetString(Convert.FromBase64String(cipherText[Prefix.Length..]));
            }

            public bool IsEncrypted(string? value)
                => !string.IsNullOrEmpty(value) && value.StartsWith(Prefix, StringComparison.Ordinal);
        }
    }
}
