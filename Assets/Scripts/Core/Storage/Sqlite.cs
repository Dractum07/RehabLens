using System;
using System.Runtime.InteropServices;
using System.Text;

namespace RehabLens.Core.Storage
{
  public sealed class SqliteException : Exception
  {
    public SqliteException(int code, string message) : base($"SQLite error {code}: {message}")
    {
      Code = code;
    }

    public int Code { get; }
  }

  /// <summary>
  ///   A deliberately thin P/Invoke layer over the native e_sqlite3 library (Assets/Plugins/SQLite:
  ///   arm64-v8a .so for Android, x86_64 .dll for the Windows Editor). No ORM and no reflection, so
  ///   nothing for IL2CPP to strip. Strings cross the boundary as UTF-8 bytes. One connection per
  ///   instance, used from the main thread only.
  /// </summary>
  public sealed class SqliteConnection : IDisposable
  {
    private const string Lib = "e_sqlite3";
    private const int Ok = 0;
    internal const int Row = 100;
    internal const int Done = 101;
    private const int OpenReadWrite = 0x2;
    private const int OpenCreate = 0x4;
    private const int OpenFullMutex = 0x10000;

    private IntPtr _db;

    public SqliteConnection(string path)
    {
      var rc = sqlite3_open_v2(Utf8(path), out _db, OpenReadWrite | OpenCreate | OpenFullMutex, IntPtr.Zero);
      if (rc != Ok)
      {
        var message = _db != IntPtr.Zero ? ErrorMessage() : "could not open " + path;
        Dispose();
        throw new SqliteException(rc, message);
      }
      sqlite3_busy_timeout(_db, 2000);
    }

    public static string LibraryVersion => FromUtf8(sqlite3_libversion());

    public bool IsOpen => _db != IntPtr.Zero;

    /// <summary>Runs a statement (or a pragma) that returns no rows of interest.</summary>
    public int Execute(string sql, params object[] args)
    {
      using var statement = Prepare(sql);
      statement.Bind(args);
      while (statement.Step())
      {
      }
      return sqlite3_changes(_db);
    }

    /// <summary>First column of the first row, or null.</summary>
    public object Scalar(string sql, params object[] args)
    {
      using var statement = Prepare(sql);
      statement.Bind(args);
      return statement.Step() ? statement.Value(0) : null;
    }

    public SqliteStatement Prepare(string sql)
    {
      EnsureOpen();
      var bytes = Utf8(sql);
      var rc = sqlite3_prepare_v2(_db, bytes, bytes.Length, out var handle, IntPtr.Zero);
      if (rc != Ok)
      {
        throw new SqliteException(rc, ErrorMessage() + " in: " + sql);
      }
      return new SqliteStatement(this, handle);
    }

    /// <summary>Runs <paramref name="body" /> in a transaction: committed if it returns, rolled back if it throws.</summary>
    public void InTransaction(Action body)
    {
      Execute("BEGIN IMMEDIATE");
      try
      {
        body();
        Execute("COMMIT");
      }
      catch
      {
        try
        {
          Execute("ROLLBACK");
        }
        catch (SqliteException)
        {
          // Already rolled back by SQLite (e.g. after SQLITE_FULL); the original error matters.
        }
        throw;
      }
    }

    public void Dispose()
    {
      if (_db != IntPtr.Zero)
      {
        sqlite3_close_v2(_db);
        _db = IntPtr.Zero;
      }
    }

    internal void Check(int rc)
    {
      if (rc != Ok && rc != Row && rc != Done)
      {
        throw new SqliteException(rc, ErrorMessage());
      }
    }

    private void EnsureOpen()
    {
      if (_db == IntPtr.Zero)
      {
        throw new ObjectDisposedException(nameof(SqliteConnection));
      }
    }

    private string ErrorMessage() => FromUtf8(sqlite3_errmsg(_db));

    internal static byte[] Utf8(string value)
    {
      // Null-terminated: the native side takes C strings.
      var count = Encoding.UTF8.GetByteCount(value);
      var bytes = new byte[count + 1];
      Encoding.UTF8.GetBytes(value, 0, value.Length, bytes, 0);
      return bytes;
    }

    internal static string FromUtf8(IntPtr ptr, int length = -1)
    {
      if (ptr == IntPtr.Zero)
      {
        return null;
      }
      if (length < 0)
      {
        length = 0;
        while (Marshal.ReadByte(ptr, length) != 0)
        {
          length++;
        }
      }
      if (length == 0)
      {
        return "";
      }
      var bytes = new byte[length];
      Marshal.Copy(ptr, bytes, 0, length);
      return Encoding.UTF8.GetString(bytes);
    }

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_close_v2(IntPtr db);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_busy_timeout(IntPtr db, int ms);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr sqlite3_errmsg(IntPtr db);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr sqlite3_libversion();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_changes(IntPtr db);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int byteCount, out IntPtr statement, IntPtr tail);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_step(IntPtr statement);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_reset(IntPtr statement);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_clear_bindings(IntPtr statement);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_finalize(IntPtr statement);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_bind_null(IntPtr statement, int index);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_bind_int64(IntPtr statement, int index, long value);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_bind_double(IntPtr statement, int index, double value);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_bind_text(IntPtr statement, int index, byte[] value, int byteCount, IntPtr destructor);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_column_count(IntPtr statement);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_column_type(IntPtr statement, int column);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern long sqlite3_column_int64(IntPtr statement, int column);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern double sqlite3_column_double(IntPtr statement, int column);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr sqlite3_column_text(IntPtr statement, int column);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int sqlite3_column_bytes(IntPtr statement, int column);
  }

  /// <summary>A prepared statement. Parameters are positional (?), 0-based in <see cref="Bind" />.</summary>
  public sealed class SqliteStatement : IDisposable
  {
    // SQLITE_TRANSIENT: SQLite copies the bound text before the call returns.
    private static readonly IntPtr Transient = new IntPtr(-1);
    private const int TypeInteger = 1;
    private const int TypeFloat = 2;
    private const int TypeNull = 5;

    private readonly SqliteConnection _connection;
    private IntPtr _handle;

    internal SqliteStatement(SqliteConnection connection, IntPtr handle)
    {
      _connection = connection;
      _handle = handle;
    }

    /// <summary>Resets the statement and binds <paramref name="args" /> in order: null, string, bool, int, long, float or double (NaN is stored as NULL).</summary>
    public SqliteStatement Bind(params object[] args)
    {
      SqliteConnection.sqlite3_reset(_handle);
      SqliteConnection.sqlite3_clear_bindings(_handle);
      if (args == null)
      {
        return this;
      }
      for (var i = 0; i < args.Length; i++)
      {
        var index = i + 1;
        int rc;
        switch (args[i])
        {
          case null:
            rc = SqliteConnection.sqlite3_bind_null(_handle, index);
            break;
          case string s:
            var bytes = SqliteConnection.Utf8(s);
            rc = SqliteConnection.sqlite3_bind_text(_handle, index, bytes, bytes.Length - 1, Transient);
            break;
          case bool b:
            rc = SqliteConnection.sqlite3_bind_int64(_handle, index, b ? 1 : 0);
            break;
          case int n:
            rc = SqliteConnection.sqlite3_bind_int64(_handle, index, n);
            break;
          case long l:
            rc = SqliteConnection.sqlite3_bind_int64(_handle, index, l);
            break;
          case float f:
            rc = float.IsNaN(f) ? SqliteConnection.sqlite3_bind_null(_handle, index) : SqliteConnection.sqlite3_bind_double(_handle, index, f);
            break;
          case double d:
            rc = double.IsNaN(d) ? SqliteConnection.sqlite3_bind_null(_handle, index) : SqliteConnection.sqlite3_bind_double(_handle, index, d);
            break;
          default:
            throw new ArgumentException($"Unsupported SQLite parameter type {args[i].GetType().Name}");
        }
        _connection.Check(rc);
      }
      return this;
    }

    /// <summary>Advances to the next row; false when done.</summary>
    public bool Step()
    {
      var rc = SqliteConnection.sqlite3_step(_handle);
      if (rc == SqliteConnection.Row)
      {
        return true;
      }
      if (rc == SqliteConnection.Done)
      {
        return false;
      }
      _connection.Check(rc);
      return false;
    }

    /// <summary>Binds and steps to completion, for re-used INSERT/UPDATE/DELETE statements.</summary>
    public void Run(params object[] args)
    {
      Bind(args);
      while (Step())
      {
      }
    }

    public bool IsNull(int column) => SqliteConnection.sqlite3_column_type(_handle, column) == TypeNull;

    public long Long(int column) => SqliteConnection.sqlite3_column_int64(_handle, column);

    public int Int(int column) => (int)SqliteConnection.sqlite3_column_int64(_handle, column);

    public float Float(int column) => IsNull(column) ? float.NaN : (float)SqliteConnection.sqlite3_column_double(_handle, column);

    public string Text(int column)
    {
      var ptr = SqliteConnection.sqlite3_column_text(_handle, column);
      return ptr == IntPtr.Zero ? null : SqliteConnection.FromUtf8(ptr, SqliteConnection.sqlite3_column_bytes(_handle, column));
    }

    public object Value(int column)
    {
      switch (SqliteConnection.sqlite3_column_type(_handle, column))
      {
        case TypeNull:
          return null;
        case TypeInteger:
          return Long(column);
        case TypeFloat:
          return SqliteConnection.sqlite3_column_double(_handle, column);
        default:
          return Text(column);
      }
    }

    public void Dispose()
    {
      if (_handle != IntPtr.Zero)
      {
        SqliteConnection.sqlite3_finalize(_handle);
        _handle = IntPtr.Zero;
      }
    }
  }
}
