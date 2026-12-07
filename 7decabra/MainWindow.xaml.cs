using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using _4decabra.Models;
using Microsoft.EntityFrameworkCore;

namespace _4decabra;

public partial class MainWindow : Window
{
    private dbaContext? _db;
    private string _currentSection = "";
    private List<ProductRow> _products = [];
    private List<StockRow> _stock = [];
    private List<OrderRow> _orders = [];
    private List<UserRow> _users = [];
    private List<CategoryRow> _categories = [];

    public MainWindow()
    {
        InitializeComponent();
    }

    private void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // Создаём настройки EF Core из строки подключения, которую можно изменить под свой SQL Server
            var options = new DbContextOptionsBuilder<dbaContext>()
                .UseSqlServer(ConnectionStringBox.Text.Trim())
                .Options;

            // Освобождаем предыдущий контекст, чтобы не держать лишнее соединение с базой
            _db?.Dispose();
            _db = new dbaContext(options);

            // Проверяем соединение до загрузки разделов, чтобы сразу показать понятную ошибку подключения
            if (!_db.Database.CanConnect())
                throw new InvalidOperationException("Не удалось подключиться к базе данных.");

            LoadAllData();
            SearchBox.IsEnabled = true;
            FilterBox.IsEnabled = true;
            SaveButton.IsEnabled = true;
            ShowSection("Products");
            StatusText.Text = $"Подключение успешно. Загружено: {_products.Count} товаров, {_orders.Count} заказов, {_users.Count} пользователей.";
        }
        catch (Exception ex)
        {
            _db?.Dispose();
            _db = null;
            MessageBox.Show($"Ошибка подключения или загрузки данных:\n{ex.Message}",
                "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "Ошибка подключения";
        }
    }

    private void LoadAllData()
    {
        if (_db == null) return;

        // Загружаем таблицы отдельно
        var products = _db.ProductsImports.AsNoTracking().ToList();
        var productNames = _db.Products.AsNoTracking().ToList();
        var categories = _db.Categs.AsNoTracking().ToList();
        var subcategories = _db.Podcategs.AsNoTracking().ToList();
        var manufacturers = _db.Proizs.AsNoTracking().ToList();
        var sizes = _db.SizesImports.AsNoTracking().ToList();
        var stockItems = _db.StockItemsImports.AsNoTracking().ToList();
        var orders = _db.OrdersImports.AsNoTracking().ToList();
        var users = _db.UsersImports.AsNoTracking().ToList();
        var roles = _db.Roles.AsNoTracking().ToList();

        // Join связывает карточку товара с названием из Products, так как в Products_import хранится только внешний ключ Name
       
        _products = (from p in products
                     join pn in productNames on p.Name equals pn.Id
                     join c0 in categories on p.Categ equals (int?)c0.Id into categoryJoin
                     from c in categoryJoin.DefaultIfEmpty()
                     join sc0 in subcategories on p.Podcateg equals (int?)sc0.Id into subcategoryJoin
                     from sc in subcategoryJoin.DefaultIfEmpty()
                     join m0 in manufacturers on p.Proiz equals (int?)m0.Id into manufacturerJoin
                     from m in manufacturerJoin.DefaultIfEmpty()
                     select new ProductRow
                     {
                         Id = p.Name,
                         Product = pn.NameProd,
                         Category = c?.Categ1 ?? "—",
                         Subcategory = sc?.Podcateg1 ?? "—",
                         Manufacturer = m?.Proizvod ?? "—",
                         Description = p.Descript ?? "",
                         MadeIn = p.Madein ?? "",
                         Price = p.Price,
                         SearchText = $"{pn.NameProd} {c?.Categ1} {sc?.Podcateg1} {m?.Proizvod} {p.Descript} {p.Madein}"
                     }).ToList();

        // Join соединяет остатки с карточками товаров и справочником размеров, чтобы показать человеку понятные названия вместо ID
        _stock = (from s in stockItems
                  join p in products on s.Name equals p.Name
                  join pn in productNames on p.Name equals pn.Id
                  join sz in sizes on s.Size equals sz.Id
                  select new StockRow
                  {
                      ProductId = s.Name,
                      Product = pn.NameProd,
                      Size = sz.Size,
                      Stock = s.Stock,
                      Category = categories.FirstOrDefault(x => x.Id == p.Categ)?.Categ1 ?? "—",
                      SearchText = $"{pn.NameProd} {sz.Size} {s.Stock} {categories.FirstOrDefault(x => x.Id == p.Categ)?.Categ1}"
                  }).ToList();

        _orders = (from o in orders
                   join u in users on o.IdUser equals u.Id
                   join st in stockItems on new { Name = o.NameProd, o.Size } equals new { st.Name, st.Size }
                   join p in products on st.Name equals p.Name
                   join pn in productNames on p.Name equals pn.Id
                   join sz in sizes on st.Size equals sz.Id
                   select new OrderRow
                   {
                       OrderId = o.IdOrder,
                       ProductId = o.NameProd,
                       SizeId = o.Size,
                       Date = o.Date,
                       User = $"{u.Fam} {u.Name} {u.Otch}".Trim(),
                       Login = u.Login,
                       Product = pn.NameProd,
                       Size = sz.Size,
                       Quantity = o.Colvo,
                       UnitPrice = o.Priceforich,
                       Total = o.Priceforich * o.Colvo,
                       SearchText = $"{o.IdOrder} {u.Fam} {u.Name} {u.Otch} {u.Login} {pn.NameProd} {sz.Size}"
                   }).ToList();

        _users = (from u in users
                  join r0 in roles on u.Role equals (int?)r0.Id into roleJoin
                  from r in roleJoin.DefaultIfEmpty()
                  select new UserRow
                  {
                      Id = u.Id,
                      Surname = u.Fam ?? "",
                      FirstName = u.Name ?? "",
                      Patronymic = u.Otch ?? "",
                      Login = u.Login ?? "",
                      Role = r?.Role1 ?? "Не назначена",
                      SearchText = $"{u.Id} {u.Fam} {u.Name} {u.Otch} {u.Login} {r?.Role1}"
                  }).ToList();

        // Join категорий с товарами считает количество связанных карточек; GroupJoin оставляет также пустые категории
        _categories = (from c in categories
                       join p in products on c.Id equals p.Categ into productGroup
                       select new CategoryRow
                       {
                           Id = c.Id,
                           Category = c.Categ1,
                           ProductsCount = productGroup.Count(),
                           SearchText = $"{c.Id} {c.Categ1}"
                       }).ToList();
    }

    private void NavigationButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string section)
            ShowSection(section);
    }

    private void ShowSection(string section)
    {
        if (_db == null)
        {
            MessageBox.Show("Сначала подключитесь к базе данных.", "Нет подключения",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _currentSection = section;
        SearchBox.Text = "";
        FilterBox.SelectionChanged -= FilterBox_SelectionChanged;
        FilterBox.Items.Clear();
        FilterBox.Items.Add("Все записи");
        FilterBox.SelectedIndex = 0;
        FilterBox.SelectionChanged += FilterBox_SelectionChanged;

        // Для каждого раздела задаём свой набор вариантов фильтрации, соответствующий полям DataGrid
        switch (section)
        {
            case "Products":
                SectionTitle.Text = "Товары";
                FilterBox.Items.Add("Без категории");
                foreach (var item in _products.Select(x => x.Category).Distinct().OrderBy(x => x)) FilterBox.Items.Add(item);
                break;
            case "Stock":
                SectionTitle.Text = "Склад";
                FilterBox.Items.Add("Нет в наличии");
                FilterBox.Items.Add("Есть в наличии");
                break;
            case "Orders":
                SectionTitle.Text = "Заказы";
                FilterBox.Items.Add("Сумма от 1000");
                FilterBox.Items.Add("Сумма до 1000");
                break;
            case "Users":
                SectionTitle.Text = "Пользователи";
                foreach (var item in _users.Select(x => x.Role).Distinct().OrderBy(x => x)) FilterBox.Items.Add(item);
                break;
            case "Categories":
                SectionTitle.Text = "Категории";
                FilterBox.Items.Add("Есть товары");
                FilterBox.Items.Add("Нет товаров");
                break;
        }
        ApplyFilters();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilters();
    private void FilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilters();

    private void ApplyFilters()
    {
        if (DataGridView == null || FilterBox.SelectedItem == null) return;
        string search = SearchBox.Text.Trim().ToLowerInvariant();
        string filter = FilterBox.SelectedItem.ToString() ?? "Все записи";

        // Where выполняет поиск по SearchText: одна строка содержит все значимые поля соответствующей записи
        switch (_currentSection)
        {
            case "Products":
                // Where по категории ограничивает выдачу выбранной категорией; второй Where применяет текстовый поиск
                DataGridView.ItemsSource = _products.Where(x =>
                    (filter == "Все записи" || (filter == "Без категории" ? x.Category == "—" : x.Category == filter)) &&
                    (search == "" || x.SearchText.ToLowerInvariant().Contains(search))).ToList();
                break;
            case "Stock":
                // Where по остатку позволяет отдельно увидеть отсутствующие товары и позиции, которые есть на складе
                DataGridView.ItemsSource = _stock.Where(x =>
                    (filter == "Все записи" || (filter == "Нет в наличии" ? (x.Stock ?? 0) <= 0 : filter == "Есть в наличии" && (x.Stock ?? 0) > 0)) &&
                    (search == "" || x.SearchText.ToLowerInvariant().Contains(search))).ToList();
                break;
            case "Orders":
                // Where по итоговой сумме разделяет крупные и небольшие заказы; текстовый Where ищет по заказчику и товару
                DataGridView.ItemsSource = _orders.Where(x =>
                    (filter == "Все записи" || (filter == "Сумма от 1000" ? (x.Total ?? 0) >= 1000 : filter == "Сумма до 1000" && (x.Total ?? 0) < 1000)) &&
                    (search == "" || x.SearchText.ToLowerInvariant().Contains(search))).OrderByDescending(x => x.Date).ToList();
                break;
            case "Users":
                // Where по роли показывает пользователей выбранной роли, а поиск проверяет ФИО и логин
                DataGridView.ItemsSource = _users.Where(x =>
                    (filter == "Все записи" || x.Role == filter) &&
                    (search == "" || x.SearchText.ToLowerInvariant().Contains(search))).OrderBy(x => x.Surname).ToList();
                break;
            case "Categories":
                // Where по количеству связанных товаров позволяет быстро найти пустые и используемые категории
                DataGridView.ItemsSource = _categories.Where(x =>
                    (filter == "Все записи" || (filter == "Есть товары" ? x.ProductsCount > 0 : filter == "Нет товаров" && x.ProductsCount == 0)) &&
                    (search == "" || x.SearchText.ToLowerInvariant().Contains(search))).OrderBy(x => x.Category).ToList();
                break;
        }
        StatusText.Text = $"Раздел: {SectionTitle.Text} | Найдено записей: {DataGridView.Items.Count}";
    }

    private void DataGridView_AutoGeneratingColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        // SearchText нужен только для LINQ-поиска, поэтому скрываем служебное поле от пользователя
        if (e.PropertyName == "SearchText")
        {
            e.Cancel = true;
            return;
        }

        // Разрешаем менять только поля, которые действительно редактируются в соответствующей таблице
        bool editable = _currentSection switch
        {
            "Products" => e.PropertyName is "Description" or "MadeIn" or "Price",
            "Stock" => e.PropertyName == "Stock",
            "Orders" => e.PropertyName is "Date" or "Quantity" or "UnitPrice",
            "Users" => e.PropertyName is "Surname" or "FirstName" or "Patronymic" or "Login",
            "Categories" => e.PropertyName == "Category",
            _ => false
        };
        if (e.Column is DataGridBoundColumn column)
            column.IsReadOnly = !editable;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_db == null) return;

        try
        {
            // Завершаем редактирование ячейки и строки до чтения изменённых значений
            DataGridView.CommitEdit(DataGridEditingUnit.Cell, true);
            DataGridView.CommitEdit(DataGridEditingUnit.Row, true);

            switch (_currentSection)
            {
                case "Products":
                    foreach (var row in _products)
                    {
                        var entity = _db.ProductsImports.FirstOrDefault(x => x.Name == row.Id);
                        if (entity == null) continue;
                        entity.Descript = row.Description;
                        entity.Madein = row.MadeIn;
                        entity.Price = row.Price;
                    }
                    break;

                case "Stock":
                    foreach (var row in _stock)
                    {
                        var entity = _db.StockItemsImports.FirstOrDefault(x =>
                            x.Name == row.ProductId && x.Size == row.SizeId);
                        if (entity != null) entity.Stock = row.Stock;
                    }
                    break;

                case "Orders":
                    foreach (var row in _orders)
                    {
                        var entity = _db.OrdersImports.FirstOrDefault(x =>
                            x.IdOrder == row.OrderId && x.NameProd == row.ProductId && x.Size == row.SizeId);
                        if (entity == null) continue;
                        entity.Date = row.Date;
                        entity.Colvo = row.Quantity;
                        entity.Priceforich = row.UnitPrice;
                    }
                    break;

                case "Users":
                    foreach (var row in _users)
                    {
                        var entity = _db.UsersImports.FirstOrDefault(x => x.Id == row.Id);
                        if (entity == null) continue;
                        entity.Fam = row.Surname;
                        entity.Name = row.FirstName;
                        entity.Otch = row.Patronymic;
                        entity.Login = row.Login;
                    }
                    break;

                case "Categories":
                    foreach (var row in _categories)
                    {
                        var entity = _db.Categs.FirstOrDefault(x => x.Id == row.Id);
                        if (entity != null) entity.Categ1 = row.Category;
                    }
                    break;
            }

            _db.SaveChanges();
            LoadAllData();
            ApplyFilters();
            MessageBox.Show("Изменения успешно сохранены.", "Сохранение",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось сохранить изменения:\n{ex.Message}", "Ошибка сохранения",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        // Dispose закрывает контекст EF Core при завершении приложения
        _db?.Dispose();
        base.OnClosed(e);
    }

    // Вспомогательные классы

    private sealed class ProductRow
    {
        public int Id { get; set; }
        public string Product { get; set; } = "";
        public string Category { get; set; } = "";
        public string Subcategory { get; set; } = "";
        public string Manufacturer { get; set; } = "";
        public string Description { get; set; } = "";
        public string MadeIn { get; set; } = "";
        public decimal? Price { get; set; }
        [Browsable(false)] public string SearchText { get; set; } = "";
    }

    private sealed class StockRow
    {
        public int ProductId { get; set; }
        [Browsable(false)] public int SizeId { get; set; }
        public string Product { get; set; } = "";
        public double? Size { get; set; }
        public int? Stock { get; set; }
        public string Category { get; set; } = "";
        [Browsable(false)] public string SearchText { get; set; } = "";
    }

    private sealed class OrderRow
    {
        public int OrderId { get; set; }
        [Browsable(false)] public int ProductId { get; set; }
        [Browsable(false)] public int SizeId { get; set; }
        public DateTime? Date { get; set; }
        public string User { get; set; } = "";
        public string Login { get; set; } = "";
        public string Product { get; set; } = "";
        public double? Size { get; set; }
        public int? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? Total { get; set; }
        [Browsable(false)] public string SearchText { get; set; } = "";
    }

    private sealed class UserRow
    {
        public int Id { get; set; }
        public string Surname { get; set; } = "";
        public string FirstName { get; set; } = "";
        public string Patronymic { get; set; } = "";
        public string Login { get; set; } = "";
        public string Role { get; set; } = "";
        [Browsable(false)] public string SearchText { get; set; } = "";
    }

    private sealed class CategoryRow
    {
        public int Id { get; set; }
        public string Category { get; set; } = "";
        public int ProductsCount { get; set; }
        [Browsable(false)] public string SearchText { get; set; } = "";
    }
}
