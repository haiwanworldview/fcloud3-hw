namespace FCloud3.Repos.Etc
{
    /// <summary>
    /// 进程内单调递增的时钟，用于为数据写入生成时间戳。
    /// RepoBaseCache的增量同步依赖“后一次写入的Updated一定大于前一次”这一假设，
    /// 但DateTime.Now在Windows上分辨率约15.6ms（SqlServer datetime列为1/300秒），
    /// 且系统时钟可能回拨（NTP校时等），都会导致该假设不成立而使同步漏行。
    /// 此处保证返回值严格递增（相同时钟刻度或时钟回拨时，在上次发号基础上+1 tick）。
    /// </summary>
    public static class MonotonicClock
    {
        private static long lastIssuedTicks;
        public static DateTime Now()
        {
            long now = DateTime.Now.Ticks;
            long last = Interlocked.Read(ref lastIssuedTicks);
            while (true)
            {
                long issued = Math.Max(now, last + 1);
                if (Interlocked.CompareExchange(ref lastIssuedTicks, issued, last) == last)
                    return new DateTime(issued, DateTimeKind.Local);
                last = Interlocked.Read(ref lastIssuedTicks);
            }
        }
    }
}
