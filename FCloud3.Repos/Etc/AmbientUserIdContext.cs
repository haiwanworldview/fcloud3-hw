namespace FCloud3.Repos.Etc
{
    /// <summary>
    /// 无 HttpContext 的后台任务（如 fire-and-forget 的 AI 生成）中传递操作用户 Id：
    /// 后台任务启动时 Push，HttpUserIdProvider 在无 HttpContext 时回退读取该值，
    /// 使后台独立作用域中解析出的 Repo/Service 仍能拿到正确的用户身份。
    /// </summary>
    public static class AmbientUserIdContext
    {
        private static readonly AsyncLocal<int> _current = new();
        public static int Current => _current.Value;

        public static IDisposable Push(int userId) => new Scope(userId);

        private sealed class Scope : IDisposable
        {
            private readonly int _previous;
            public Scope(int userId)
            {
                _previous = _current.Value;
                _current.Value = userId;
            }
            public void Dispose() => _current.Value = _previous;
        }
    }
}
