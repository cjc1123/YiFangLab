using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;

namespace YiFangLab.Models;

/// <summary>命中词拆分后的一段文字：IsMatch 为真时在页面上用 &lt;mark&gt; 标出。</summary>
public sealed record SearchTextPart(string Text, bool IsMatch);

/// <summary>一条搜索结果。标题与摘要已按关键词切好，视图只负责输出。</summary>
public sealed record SearchHit(
    string Title,
    string Snippet,
    string Url,
    string Meta,
    DateTime? Timestamp,
    IReadOnlyList<SearchTextPart> TitleParts,
    IReadOnlyList<SearchTextPart> SnippetParts);

/// <summary>按内容类型分组的结果，Total 是数据库里的总数，Hits 只是前若干条。</summary>
public sealed record SearchGroup(
    string Key,
    string Title,
    string Description,
    int Total,
    IReadOnlyList<SearchHit> Hits);

/// <summary>搜索页与结果 partial 共用的模型。HasQuery 为假时显示空状态引导。</summary>
public sealed record SearchPageViewModel(
    string Query,
    bool HasQuery,
    int Total,
    IReadOnlyList<SearchGroup> Groups);

/// <summary>输入框下方的一条标题建议。</summary>
public sealed record SearchSuggestion(string Title, string Url, string Kind);

/// <summary>把文本按关键词切成普通段与命中段，大小写不敏感。</summary>
public static class SearchHighlighter
{
    public static IReadOnlyList<SearchTextPart> Split(string? text, string? query)
    {
        var source = text ?? string.Empty;
        var needle = (query ?? string.Empty).Trim();

        if (source.Length == 0)
        {
            return [new SearchTextPart(string.Empty, false)];
        }

        if (needle.Length == 0)
        {
            return [new SearchTextPart(source, false)];
        }

        var parts = new List<SearchTextPart>();
        var start = 0;

        while (start < source.Length)
        {
            var index = source.IndexOf(needle, start, StringComparison.CurrentCultureIgnoreCase);
            if (index < 0)
            {
                parts.Add(new SearchTextPart(source[start..], false));
                break;
            }

            if (index > start)
            {
                parts.Add(new SearchTextPart(source[start..index], false));
            }

            parts.Add(new SearchTextPart(source.Substring(index, needle.Length), true));
            start = index + needle.Length;
        }

        if (parts.Count == 0)
        {
            parts.Add(new SearchTextPart(source, false));
        }

        return parts;
    }

    /// <summary>把命中位置附近的文字截成一句摘要，换行压成空格。</summary>
    public static string Excerpt(string? text, string query, int maxLength = 120)
    {
        var source = (text ?? string.Empty)
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();

        if (source.Length <= maxLength)
        {
            return source;
        }

        var needle = (query ?? string.Empty).Trim();
        var index = needle.Length == 0
            ? -1
            : source.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase);

        if (index < 0)
        {
            return source[..maxLength] + "…";
        }

        var start = Math.Max(0, index - (maxLength / 3));
        var length = Math.Min(maxLength, source.Length - start);
        var excerpt = source.Substring(start, length).Trim();

        return (start > 0 ? "…" : string.Empty) + excerpt + (start + length < source.Length ? "…" : string.Empty);
    }

    /// <summary>把切好的段落编码成安全 HTML，命中段包 &lt;mark&gt;。</summary>
    public static IHtmlContent ToHtml(IReadOnlyList<SearchTextPart> parts)
    {
        var builder = new StringBuilder();
        foreach (var part in parts)
        {
            if (part.IsMatch)
            {
                builder.Append("<mark>")
                    .Append(HtmlEncoder.Default.Encode(part.Text))
                    .Append("</mark>");
            }
            else
            {
                builder.Append(HtmlEncoder.Default.Encode(part.Text));
            }
        }

        return new HtmlString(builder.ToString());
    }
}
