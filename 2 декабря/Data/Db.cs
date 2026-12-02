using System.Collections.Generic;
using System.Data.SqlClient;
using System.Data;
using ChudoObuv.Models;
namespace ChudoObuv.Data
{
    public static class Db
    {
        // Строка подключения
        private const string ConnectionString =
    @"Data Source=DAV_YOUSKY\SQLEXPRESS;Initial Catalog=ChudoObuv;Integrated Security=True;TrustServerCertificate=True";
        public static SqlConnection Connection() { return new SqlConnection(ConnectionString); }
        public static DataTable Table(string sql, params SqlParameter[] p) { using (var c=Connection()) using(var a=new SqlDataAdapter(sql,c)) { if(p!=null) a.SelectCommand.Parameters.AddRange(p); var t=new DataTable(); a.Fill(t); return t; } }
        public static int Exec(string sql, params SqlParameter[] p) { using(var c=Connection()) using(var cmd=new SqlCommand(sql,c)) { if(p!=null) cmd.Parameters.AddRange(p); c.Open(); return cmd.ExecuteNonQuery(); } }
        public static object Scalar(string sql, params SqlParameter[] p) { using(var c=Connection()) using(var cmd=new SqlCommand(sql,c)) { if(p!=null) cmd.Parameters.AddRange(p); c.Open(); return cmd.ExecuteScalar(); } }
        public static SqlParameter P(string n, object v) { return new SqlParameter(n,v ?? System.DBNull.Value); }
        public static User Login(string login) { var t=Table("SELECT u.*,r.Name AS Role FROM Users u JOIN Roles r ON r.Id=u.RoleId WHERE u.Login=@l",P("@l",login)); if(t.Rows.Count==0)return null; var r=t.Rows[0]; return new User { Id=(int)r["Id"],LastName=r["LastName"].ToString(),FirstName=r["FirstName"].ToString(),Patronymic=r["Patronymic"].ToString(),Login=r["Login"].ToString(),RoleId=(int)r["RoleId"],Role=r["Role"].ToString()}; }
        public static List<Product> Products(string search, string category, string sort) { string order=sort=="Цена ↑"?"p.Price ASC":sort=="Цена ↓"?"p.Price DESC":"p.Name"; var t=Table("SELECT p.Id,c.Name Category,s.Name Subcategory,p.Image,p.Name,m.Name Manufacturer,p.Description,p.Composition,p.Price,ISNULL(SUM(st.Quantity),0) TotalStock FROM Products p JOIN Categories c ON c.Id=p.CategoryId JOIN Subcategories s ON s.Id=p.SubcategoryId JOIN Manufacturers m ON m.Id=p.ManufacturerId LEFT JOIN StockItems st ON st.ProductId=p.Id WHERE (p.Name LIKE @q OR m.Name LIKE @q OR c.Name LIKE @q) AND (@cat=N'Все категории' OR c.Name=@cat) GROUP BY p.Id,c.Name,s.Name,p.Image,p.Name,m.Name,p.Description,p.Composition,p.Price ORDER BY "+order, P("@q","%"+(search??"")+"%"),P("@cat",category??"Все категории")); var list=new List<Product>(); foreach(DataRow r in t.Rows) list.Add(new Product{Id=(int)r["Id"],Category=r["Category"].ToString(),Subcategory=r["Subcategory"].ToString(),Image=r["Image"].ToString(),Name=r["Name"].ToString(),Manufacturer=r["Manufacturer"].ToString(),Description=r["Description"].ToString(),Composition=r["Composition"].ToString(),Price=(decimal)r["Price"],TotalStock=(int)r["TotalStock"]}); return list; }
    }
}