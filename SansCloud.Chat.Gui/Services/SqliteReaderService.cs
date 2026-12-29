using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.Sqlite;

namespace SansCloud.Chat.Gui.Services;

public static class SqliteReaderService
{
    public static List<string> GetTableNames(string dbPath)
    {
        var tables = new List<string>();
        var connStr = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        using var conn = new SqliteConnection(connStr);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' ORDER BY name;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    public static DataTable ReadTablePreview(string dbPath, string tableName, int limit = 200)
    {
        var dt = new DataTable();
        var connStr = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        using var conn = new SqliteConnection(connStr);
        conn.Open();

        string safeTable = "\"" + tableName.Replace("\"", "\"\"") + "\"";
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT * FROM {safeTable} LIMIT {limit};";
        using var reader = cmd.ExecuteReader();

        for (int i = 0; i < reader.FieldCount; i++)
        {
            string colName = reader.GetName(i);
            if (string.IsNullOrWhiteSpace(colName)) colName = $"col_{i}";
            dt.Columns.Add(colName, typeof(string));
        }

        while (reader.Read())
        {
            var row = dt.NewRow();
            for (int i = 0; i < reader.FieldCount; i++)
            {
                if (reader.IsDBNull(i))
                {
                    row[i] = "<NULL>";
                }
                else
                {
                    object val = reader.GetValue(i);
                    string text = val is byte[] bytes
                        ? $"[BLOB {bytes.Length} bytes]"
                        : val.ToString() ?? "";

                    if (text.Length > 4000)
                    {
                        text = text[..4000] + $"... [truncated {text.Length:N0} chars]";
                    }
                    row[i] = text;
                }
            }
            dt.Rows.Add(row);
        }

        return dt;
    }
}

