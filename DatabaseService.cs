using System.IO;
using Microsoft.Data.Sqlite;

namespace NotionLite;

public class DatabaseService
{
    private readonly string _connectionString;

    public DatabaseService()
    {
        var appDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NotionLite");
        Directory.CreateDirectory(appDir);
        var dbPath = Path.Combine(appDir, "notionlite.db");
        _connectionString = $"Data Source={dbPath}";
        Initialize();
    }

    private void Initialize()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Pages (
                Id TEXT PRIMARY KEY,
                ParentId TEXT NULL,
                Icon TEXT NOT NULL,
                Title TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Blocks (
                Id TEXT PRIMARY KEY,
                PageId TEXT NOT NULL,
                SortOrder INTEGER NOT NULL,
                Type TEXT NOT NULL,
                Content TEXT NOT NULL,
                IsChecked INTEGER NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public List<NotePage> LoadAllPagesTree()
    {
        var map = new Dictionary<string, NotePage>();

        using (var conn = new SqliteConnection(_connectionString))
        {
            conn.Open();

            var pageCmd = conn.CreateCommand();
            pageCmd.CommandText = "SELECT Id, ParentId, Icon, Title, UpdatedAt FROM Pages ORDER BY Title";
            using (var reader = pageCmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var page = new NotePage
                    {
                        Id = reader.GetString(0),
                        ParentId = reader.IsDBNull(1) ? null : reader.GetString(1),
                        Icon = reader.GetString(2),
                        Title = reader.GetString(3),
                        UpdatedAt = DateTime.TryParse(reader.GetString(4), out var dt) ? dt : DateTime.UtcNow
                    };
                    map[page.Id] = page;
                }
            }

            var blockCmd = conn.CreateCommand();
            blockCmd.CommandText = "SELECT Id, PageId, SortOrder, Type, Content, IsChecked FROM Blocks ORDER BY SortOrder";
            using (var reader = blockCmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var block = new NoteBlock
                    {
                        Id = reader.GetString(0),
                        PageId = reader.GetString(1),
                        SortOrder = reader.GetInt32(2),
                        Type = Enum.TryParse<BlockType>(reader.GetString(3), out var bt) ? bt : BlockType.Paragraph,
                        Content = reader.GetString(4),
                        IsChecked = reader.GetInt32(5) != 0
                    };
                    if (map.TryGetValue(block.PageId, out var page))
                        page.Blocks.Add(block);
                }
            }
        }

        var roots = new List<NotePage>();
        foreach (var page in map.Values)
        {
            if (!string.IsNullOrWhiteSpace(page.ParentId) && map.TryGetValue(page.ParentId, out var parent))
                parent.Children.Add(page);
            else
                roots.Add(page);
        }

        return roots;
    }

    public void SavePage(NotePage page)
    {
        page.UpdatedAt = DateTime.UtcNow;

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();

        var upsertPage = conn.CreateCommand();
        upsertPage.Transaction = tx;
        upsertPage.CommandText = """
            INSERT INTO Pages (Id, ParentId, Icon, Title, UpdatedAt)
            VALUES ($id, $parentId, $icon, $title, $updatedAt)
            ON CONFLICT(Id) DO UPDATE SET
                ParentId = excluded.ParentId,
                Icon = excluded.Icon,
                Title = excluded.Title,
                UpdatedAt = excluded.UpdatedAt;
            """;
        upsertPage.Parameters.AddWithValue("$id", page.Id);
        upsertPage.Parameters.AddWithValue("$parentId", (object?)page.ParentId ?? DBNull.Value);
        upsertPage.Parameters.AddWithValue("$icon", page.Icon);
        upsertPage.Parameters.AddWithValue("$title", page.Title);
        upsertPage.Parameters.AddWithValue("$updatedAt", page.UpdatedAt.ToString("O"));
        upsertPage.ExecuteNonQuery();

        var deleteBlocks = conn.CreateCommand();
        deleteBlocks.Transaction = tx;
        deleteBlocks.CommandText = "DELETE FROM Blocks WHERE PageId = $pageId";
        deleteBlocks.Parameters.AddWithValue("$pageId", page.Id);
        deleteBlocks.ExecuteNonQuery();

        for (int i = 0; i < page.Blocks.Count; i++)
        {
            var b = page.Blocks[i];
            var ins = conn.CreateCommand();
            ins.Transaction = tx;
            ins.CommandText = """
                INSERT INTO Blocks (Id, PageId, SortOrder, Type, Content, IsChecked)
                VALUES ($id, $pageId, $sort, $type, $content, $checked);
                """;
            ins.Parameters.AddWithValue("$id", b.Id);
            ins.Parameters.AddWithValue("$pageId", page.Id);
            ins.Parameters.AddWithValue("$sort", i);
            ins.Parameters.AddWithValue("$type", b.Type.ToString());
            ins.Parameters.AddWithValue("$content", b.Content);
            ins.Parameters.AddWithValue("$checked", b.IsChecked ? 1 : 0);
            ins.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public void DeletePageRecursive(string pageId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var childIds = new List<string>();
        using (var getChildren = conn.CreateCommand())
        {
            getChildren.CommandText = "SELECT Id FROM Pages WHERE ParentId = $pid";
            getChildren.Parameters.AddWithValue("$pid", pageId);
            using var reader = getChildren.ExecuteReader();
            while (reader.Read())
                childIds.Add(reader.GetString(0));
        }

        foreach (var childId in childIds)
            DeletePageRecursive(childId);

        using var delBlocks = conn.CreateCommand();
        delBlocks.CommandText = "DELETE FROM Blocks WHERE PageId = $id";
        delBlocks.Parameters.AddWithValue("$id", pageId);
        delBlocks.ExecuteNonQuery();

        using var delPage = conn.CreateCommand();
        delPage.CommandText = "DELETE FROM Pages WHERE Id = $id";
        delPage.Parameters.AddWithValue("$id", pageId);
        delPage.ExecuteNonQuery();
    }
}