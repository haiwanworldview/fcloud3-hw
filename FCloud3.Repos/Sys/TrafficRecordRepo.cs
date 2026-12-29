using FCloud3.DbContexts;
using FCloud3.Entities.Sys;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;

namespace FCloud3.Repos.Sys
{
    public class TrafficRecordRepo(FCloudContext ctx)
    {
        /// <summary>写入一条请求记录（独立保存，避免影响主流程事务）</summary>
        public void Record(string path, string method, int statusCode,
            long reqBytes, long respBytes, int elapsedMs)
        {
            var now = DateTime.Now;
            var item = new TrafficRecord
            {
                Path = (path ?? "").Trim(),
                Method = method ?? "GET",
                StatusCode = statusCode,
                ReqBytes = reqBytes,
                RespBytes = respBytes,
                ElapsedMs = elapsedMs,
                CreatorUserId = 0,
                Created = now,
                Updated = now,
                Deleted = false
            };
            ctx.TrafficRecords.Add(item);
            ctx.SaveChanges();
        }

        public IQueryable<TrafficRecord> InRange(DateTime? start)
        {
            var q = ctx.TrafficRecords.Where(x => !x.Deleted);
            if (start.HasValue)
                q = q.Where(x => x.Created >= start.Value);
            return q;
        }

        /// <summary>精确时间窗：Created ∈ [start, end)。</summary>
        public IQueryable<TrafficRecord> InWindow(DateTime start, DateTime end)
        {
            return ctx.TrafficRecords
                .Where(x => !x.Deleted && x.Created >= start && x.Created < end);
        }

        /// <summary>最近一条请求的时间（无记录时返回 null）。</summary>
        public DateTime? LastCreated()
        {
            var q = ctx.TrafficRecords.Where(x => !x.Deleted);
            if (!q.Any()) return null;
            return q.Max(x => x.Created);
        }
    }
}
