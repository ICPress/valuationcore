using System.Reflection;
using System.Globalization;
using System.Text.RegularExpressions;
using MySql.Data.MySqlClient;
namespace Platform.Valuation;

public static class SqlStore
{
    public static string Column(string name) => Regex.Replace(name, "(?<!^)([A-Z])", "_$1").ToLowerInvariant();
    public static async Task<List<T>> Query<T>(MySqlConnection c,string sql,MySqlTransaction? tx=null,params (string,object?)[] args) where T:new()
    {
        using var cmd=new MySqlCommand(sql,c,tx){CommandTimeout=120};
        foreach(var (k,v) in args) cmd.Parameters.AddWithValue(k,v??DBNull.Value);
        using var r=await cmd.ExecuteReaderAsync();
        var props=typeof(T).GetProperties().Where(p=>p.CanWrite).ToDictionary(p=>Column(p.Name),StringComparer.OrdinalIgnoreCase);
        var result=new List<T>();
        while(await r.ReadAsync())
        {
            var row=new T();
            for(int i=0;i<r.FieldCount;i++) if(!r.IsDBNull(i)&&props.TryGetValue(r.GetName(i),out var p))
            {
                var t=Nullable.GetUnderlyingType(p.PropertyType)??p.PropertyType;
                p.SetValue(row,Convert.ChangeType(r.GetValue(i),t,CultureInfo.InvariantCulture));
            }
            result.Add(row);
        }
        return result;
    }
    public static async Task<int> Execute(MySqlConnection c,string sql,MySqlTransaction? tx=null,params (string,object?)[] args)
    {
        using var cmd=new MySqlCommand(sql,c,tx){CommandTimeout=120};
        foreach(var (k,v) in args)cmd.Parameters.AddWithValue(k,v??DBNull.Value);
        return await cmd.ExecuteNonQueryAsync();
    }
    public static async Task Save<T>(MySqlConnection c,string table,T row,MySqlTransaction? tx=null)
    {
        if(!Regex.IsMatch(table,"^[a-z_]+$"))throw new ArgumentException("Invalid table");
        var ps=typeof(T).GetProperties().Where(p=>p.CanRead&&!Attribute.IsDefined(p,typeof(System.ComponentModel.DataAnnotations.Schema.NotMappedAttribute))).ToArray();
        var cols=ps.Select(p=>"`"+Column(p.Name)+"`").ToArray();
        await Execute(c,$"INSERT INTO `{table}` ({string.Join(',',cols)}) VALUES ({string.Join(',',ps.Select((p,i)=>"@p"+i))}) ON DUPLICATE KEY UPDATE {string.Join(',',cols.Select(n=>$"{n}=VALUES({n})"))}",tx,ps.Select((p,i)=>("@p"+i,p.GetValue(row))).ToArray());
    }
}
