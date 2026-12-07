using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace YiFangLab.Services;

/// <summary>
/// 并发写冲突的判定：唯一索引或主键撞车（SQL Server 2601、2627），
/// 以及「要删改的那一行已经被别的请求删掉了」（DbUpdateConcurrencyException）。
/// 用来把这类冲突变成中文提示或库里的真实状态，而不是 500。
/// </summary>
public static class DbConflict
{
    public static bool IsUniqueViolation(DbUpdateException exception) =>
        FindSqlException(exception) is { Number: 2601 or 2627 };

    public static bool IsConcurrencyOrUnique(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException || IsUniqueViolation(exception);

    private static SqlException? FindSqlException(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                return sql;
            }
        }

        return null;
    }
}
