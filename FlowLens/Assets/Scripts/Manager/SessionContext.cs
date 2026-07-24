namespace FlowLens.Manager
{
    /// <summary>
    /// 跨场景的轻量会话上下文（非持久化）。
    /// 主要用于把「当前选中观察点」从地图传递给望远镜场景。
    /// </summary>
    public static class SessionContext
    {
        /// <summary>进入望远镜时选中的观察点 ID。</summary>
        public static string SelectedNodeId;

        /// <summary>望远镜返回地图后是否需要刷新（保留扩展位）。</summary>
        public static bool TelescopeDirty;
    }
}
