using System;

namespace FlowLens.Data
{
    /// <summary>
    /// 标题精炼工具：把用户输入的（可能很长的）名字/目标压缩成适合节点展示的短标题。
    /// 规则：取首行 → 取首个句子片段（按中英文标点切分）→ 超长则截断并追加省略号。
    /// </summary>
    public static class TitleUtils
    {
        public const int DefaultMaxChars = 16;

        private static readonly char[] LineBreaks = { '\n', '\r' };

        // 句子/子句分隔符（中英文），用于从长文本中提取第一个“重点”片段。
        private static readonly char[] SentenceDelimiters =
        {
            '。', '！', '？', '；', '\uFF0E', // 。！？；．
            '.', '!', '?', ';',
            '，', ',', '、', '：', ':',
        };

        /// <summary>
        /// 生成用于节点展示的精炼标题：优先使用 name，为空时回退到 goal。
        /// </summary>
        public static string ToConciseTitle(string name, string goal, int maxChars = DefaultMaxChars)
        {
            string source = !string.IsNullOrWhiteSpace(name) ? name : goal;
            return Summarize(source, maxChars);
        }

        /// <summary>
        /// 从任意文本提取精炼标题。返回值保证非 null；输入为空时返回空串。
        /// </summary>
        public static string Summarize(string text, int maxChars = DefaultMaxChars)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            if (maxChars < 4) maxChars = 4;

            string trimmed = text.Trim();

            // 1) 取第一非空行
            int lineEnd = trimmed.IndexOfAny(LineBreaks);
            if (lineEnd >= 0) trimmed = trimmed.Substring(0, lineEnd).Trim();

            // 2) 若首行仍较长，取第一个句子/子句片段
            if (CharLength(trimmed) > maxChars)
            {
                int cut = trimmed.IndexOfAny(SentenceDelimiters);
                if (cut > 0)
                {
                    string clause = trimmed.Substring(0, cut).Trim();
                    if (!string.IsNullOrEmpty(clause)) trimmed = clause;
                }
            }

            // 3) 仍超长则按字符数截断并追加省略号
            if (CharLength(trimmed) > maxChars)
                trimmed = trimmed.Substring(0, maxChars).TrimEnd() + "…";

            return trimmed;
        }

        private static int CharLength(string s) => s?.Length ?? 0;
    }
}
