// ============================================================
// WorkspaceRepository.cs
// WorkspaceState 的持久化层（crash-safe 写盘）+ 工作区索引维护。
//
// 默认存储目录：Application.persistentDataPath/FlowLens/Workspaces/
//   · {workspaceId}.json  单个工作区
//   · index.json          工作区列表索引（供 Nest Journal 恢复）
//
// 写盘策略：json -> .tmp -> File.Replace/Move，旧文件始终完好。
// ============================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using UnityEngine;

namespace FlowLens.Data
{
    public class WorkspaceRepository
    {
        private readonly string _saveDir;
        private readonly string _indexPath;
        private readonly JsonSerializerSettings _settings;

        public WorkspaceRepository(string saveDir = null)
        {
            _saveDir = saveDir ?? Path.Combine(Application.persistentDataPath, "FlowLens", "Workspaces");
            Directory.CreateDirectory(_saveDir);
            _indexPath = Path.Combine(_saveDir, "index.json");

            _settings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                Converters = { new StringEnumConverter() },
                NullValueHandling = NullValueHandling.Ignore,
            };
        }

        public string GetSavePath(string workspaceId) => Path.Combine(_saveDir, $"{workspaceId}.json");
        public bool Exists(string workspaceId) => File.Exists(GetSavePath(workspaceId));

        public void Save(WorkspaceState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (string.IsNullOrWhiteSpace(state.workspaceId)) throw new ArgumentException("workspaceId cannot be empty");

            state.updatedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            string json = JsonConvert.SerializeObject(state, _settings);
            string finalPath = GetSavePath(state.workspaceId);
            string tmpPath = finalPath + ".tmp";

            File.WriteAllText(tmpPath, json, Encoding.UTF8);
            if (File.Exists(finalPath)) File.Replace(tmpPath, finalPath, null);
            else File.Move(tmpPath, finalPath);

            UpdateIndex(state);
        }

        public WorkspaceState Load(string workspaceId)
        {
            if (string.IsNullOrWhiteSpace(workspaceId)) throw new ArgumentException("workspaceId cannot be empty");
            string path = GetSavePath(workspaceId);
            if (!File.Exists(path)) throw new FileNotFoundException($"Workspace not found: {path}", path);
            string json = File.ReadAllText(path, Encoding.UTF8);
            return JsonConvert.DeserializeObject<WorkspaceState>(json, _settings);
        }

        public WorkspaceState TryLoad(string workspaceId)
        {
            try { return Load(workspaceId); }
            catch (Exception) { return null; }
        }

        public void Delete(string workspaceId)
        {
            TryDelete(GetSavePath(workspaceId));
            TryDelete(GetSavePath(workspaceId) + ".tmp");
            RemoveFromIndex(workspaceId);
        }

        // ── 索引 ─────────────────────────────────────────────

        public WorkspaceIndex LoadIndex()
        {
            try
            {
                if (!File.Exists(_indexPath)) return new WorkspaceIndex();
                string json = File.ReadAllText(_indexPath, Encoding.UTF8);
                return JsonConvert.DeserializeObject<WorkspaceIndex>(json, _settings) ?? new WorkspaceIndex();
            }
            catch (Exception)
            {
                return new WorkspaceIndex();
            }
        }

        public void UpdateIndex(WorkspaceState state)
        {
            var index = LoadIndex();
            var entry = index.workspaces.Find(e => e != null && e.workspaceId == state.workspaceId);
            if (entry == null)
            {
                entry = new WorkspaceIndexEntry { workspaceId = state.workspaceId, createdAt = state.createdAt };
                index.workspaces.Add(entry);
            }

            entry.title = state.title;
            entry.goal = state.goal;
            entry.status = state.status;
            entry.updatedAt = state.updatedAt;
            entry.leafCount = WorkspaceQueryService.GetLeafCount(state);
            entry.verifiedCount = WorkspaceQueryService.GetVerifiedCount(state);

            WriteIndex(index);
        }

        private void RemoveFromIndex(string workspaceId)
        {
            var index = LoadIndex();
            index.workspaces.RemoveAll(e => e != null && e.workspaceId == workspaceId);
            WriteIndex(index);
        }

        private void WriteIndex(WorkspaceIndex index)
        {
            string json = JsonConvert.SerializeObject(index, _settings);
            string tmp = _indexPath + ".tmp";
            File.WriteAllText(tmp, json, Encoding.UTF8);
            if (File.Exists(_indexPath)) File.Replace(tmp, _indexPath, null);
            else File.Move(tmp, _indexPath);
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
        }
    }
}
