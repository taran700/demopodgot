using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.EntityFrameworkCore;
using _3decabra.Models;

namespace _3decabra;

public partial class MainWindow : Window
{
    private UsersImport? user;
    private bool ordersMode;
    private bool detailsMode;
    private int? currentOrderId;
    private int? activeOrderId;

    public MainWindow()
    {
        InitializeComponent();
        LoadCatalog();
    }

    private bool IsAdmin => user?.RoleNavigation?.Role1?.Contains("админ", StringComparison.OrdinalIgnoreCase) == true;
    private bool IsManager => user?.RoleNavigation?.Role1?.Contains("менедж", StringComparison.OrdinalIgnoreCase) == true;
    private bool CanManageOrders => IsAdmin || IsManager;

    private void UpdateAccess()
    {
        UserInfo.Text = user == null ? "Гость" : $"{user.Fam} {user.Name} {user.Otch} ({user.RoleNavigation?.Role1})";
        OrderButton.IsEnabled = user != null && !ordersMode;
        OrdersButton.IsEnabled = CanManageOrders;
        DetailsButton.IsEnabled = CanManageOrders && ordersMode && !detailsMode;
        DeleteButton.IsEnabled = CanManageOrders && ordersMode;
        EditButton.IsEnabled = IsAdmin && ordersMode && detailsMode;
    }

    private void Login_Click(object sender, RoutedEventArgs e)
    {
        var login = LoginBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(login))
        {
            MessageBox.Show("Введите логин.");
            return;
        }

        try
        {
            using var db = new dbaContext();
            activeOrderId = null;
            user = db.UsersImports.Include(x => x.RoleNavigation)
                .FirstOrDefault(x => x.Login == login);
            if (user == null)
            {
                MessageBox.Show("Пользователь с таким логином не найден.");
                return;
            }
            UpdateAccess();
            LoadCatalog();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось выполнить вход. Проверьте подключение к базе данных.\n" + ex.Message);
        }
    }

    private void Guest_Click(object sender, RoutedEventArgs e)
    {
        user = null;
        ordersMode = false;
        detailsMode = false;
        currentOrderId = null;
        UpdateAccess();
        LoadCatalog();
    }

    private ImageSource? LoadProductImage(string? imageName)
    {
        if (string.IsNullOrWhiteSpace(imageName)) return null;
        try
        {
            var file = Path.GetFileName(imageName);
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images", file);
            if (!File.Exists(path)) return null;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(path);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            return bitmap;
        }
        catch { return null; }
    }

    private void LoadCatalog()
    {
        try
        {
            using var db = new dbaContext();
            var stockRows = db.StockItemsImports
                .Include(x => x.NameNavigation).ThenInclude(x => x.NameNavigation)
                .Include(x => x.NameNavigation).ThenInclude(x => x.CategNavigation)
                .Include(x => x.SizeNavigation)
                .Where(x => (x.Stock ?? 0) > 0)
                .AsEnumerable().ToList();

            var totals = stockRows.GroupBy(x => x.Name)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Stock ?? 0));

            var rows = stockRows.Select(x => new CatalogRow
            {
                ProductId = x.Name,
                SizeId = x.Size,
                Model = x.NameNavigation?.NameNavigation?.NameProd ?? x.Name.ToString(),
                Size = x.SizeNavigation?.Size,
                Available = x.Stock ?? 0,
                TotalAvailable = totals.GetValueOrDefault(x.Name),
                Price = x.NameNavigation?.Price,
                Category = x.NameNavigation?.CategNavigation?.Categ1,
                Country = x.NameNavigation?.Madein,
                Image = LoadProductImage(x.NameNavigation?.Img)
            }).Where(x => string.IsNullOrWhiteSpace(SearchBox.Text) ||
                x.Model.Contains(SearchBox.Text.Trim(), StringComparison.OrdinalIgnoreCase) ||
                (x.Category?.Contains(SearchBox.Text.Trim(), StringComparison.OrdinalIgnoreCase) ?? false))
              .OrderBy(x => x.Model).ThenBy(x => x.Size).ToList();

            GridData.ItemsSource = rows;
            ordersMode = false;
            detailsMode = false;
            currentOrderId = null;
            GridData.Columns.Clear();
            GridData.AutoGenerateColumns = false;
            GridData.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Фото",
                Width = 85,
                CellTemplate = CreateImageTemplate()
            });
            AddColumn("Модель", "Model", 2);
            AddColumn("Размер", "Size", 0.7);
            AddColumn("В наличии", "Available", 0.8);
            AddColumn("Всего модели", "TotalAvailable", 1);
            AddColumn("Цена, руб.", "Price", 1);
            AddColumn("Категория", "Category", 1.2);
            AddColumn("Производство", "Country", 1.2);
            PageTitle("Каталог товаров", "Выберите модель и размер, затем оформите заказ");
            UpdateAccess();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось загрузить каталог: " + ex.Message);
        }
    }

    private static DataTemplate CreateImageTemplate()
    {
        var factory = new FrameworkElementFactory(typeof(Image));
        factory.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding("Image"));
        factory.SetValue(FrameworkElement.WidthProperty, 64.0);
        factory.SetValue(FrameworkElement.HeightProperty, 34.0);
        factory.SetValue(Image.StretchProperty, Stretch.Uniform);
        return new DataTemplate { VisualTree = factory };
    }

    private void AddColumn(string header, string binding, double width)
    {
        GridData.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new System.Windows.Data.Binding(binding),
            Width = width == 2 ? new DataGridLength(2, DataGridLengthUnitType.Star) :
                new DataGridLength(width, DataGridLengthUnitType.Star)
        });
    }

    private void PageTitle(string title, string subtitle)
    {
        Title = $"Чудо Обувь — {title}";
    }

    private void GridData_LoadingRow(object sender, DataGridRowEventArgs e)
    {
        if (e.Row.Item is CatalogRow row && row.TotalAvailable <= 3)
            e.Row.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ff8080"));
        else
            e.Row.ClearValue(DataGridRow.BackgroundProperty);
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded && !ordersMode) LoadCatalog();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (ordersMode)
        {
            if (detailsMode && currentOrderId.HasValue) LoadOrderDetails(currentOrderId.Value);
            else Orders_Click(sender, e);
        }
        else LoadCatalog();
    }

    private void Order_Click(object sender, RoutedEventArgs e)
    {
        if (user == null || GridData.SelectedItem is not CatalogRow row)
        {
            MessageBox.Show("Сначала войдите в систему и выберите товар.");
            return;
        }

        var input = Microsoft.VisualBasic.Interaction.InputBox("Количество пар:", "Оформление заказа", "1");
        if (!int.TryParse(input, out int quantity) || quantity <= 0) return;

        try
        {
            using var db = new dbaContext();
            var stock = db.StockItemsImports.FirstOrDefault(x => x.Name == row.ProductId && x.Size == row.SizeId);
            if (stock == null || (stock.Stock ?? 0) < quantity)
            {
                MessageBox.Show("Недостаточно товара выбранного размера.");
                return;
            }

            int orderId = activeOrderId ??
                ((db.OrdersImports.Select(x => (int?)x.IdOrder).Max() ?? 0) + 1);
            var existing = db.OrdersImports.FirstOrDefault(x =>
                x.IdOrder == orderId && x.NameProd == row.ProductId && x.Size == row.SizeId);

            if (existing != null)
            {
                existing.Colvo = (existing.Colvo ?? 0) + quantity;
            }
            else
            {
                db.OrdersImports.Add(new OrdersImport
                {
                    IdOrder = orderId,
                    Date = DateTime.Now,
                    IdUser = user.Id,
                    NameProd = row.ProductId,
                    Size = row.SizeId,
                    Colvo = quantity,
                    Priceforich = row.Price
                });
            }

            stock.Stock = (stock.Stock ?? 0) - quantity;
            activeOrderId = orderId;
            db.SaveChanges();
            MessageBox.Show("Заказ оформлен.");
            LoadCatalog();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось оформить заказ: " + ex.Message);
        }
    }

    private void Orders_Click(object sender, RoutedEventArgs e)
    {
        if (!CanManageOrders) return;
        try
        {
            using var db = new dbaContext();
            var rows = db.OrdersImports.Include(x => x.IdUserNavigation)
                .AsEnumerable().GroupBy(x => x.IdOrder).Select(g => new OrderRow
                {
                    Id = g.Key,
                    Date = g.Min(x => x.Date),
                    Customer = $"{g.First().IdUserNavigation?.Fam} {g.First().IdUserNavigation?.Name} {g.First().IdUserNavigation?.Otch}".Trim(),
                    Positions = g.Count(),
                    Total = g.Sum(x => (x.Colvo ?? 0) * (x.Priceforich ?? 0))
                }).OrderByDescending(x => x.Date).ToList();

            GridData.ItemsSource = rows;
            GridData.Columns.Clear();
            GridData.AutoGenerateColumns = true;
            ordersMode = true;
            detailsMode = false;
            currentOrderId = null;
            PageTitle("Заказы", "Выберите заказ, чтобы посмотреть его состав");
            UpdateAccess();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось загрузить заказы: " + ex.Message);
        }
    }

    private void Details_Click(object sender, RoutedEventArgs e)
    {
        if (GridData.SelectedItem is not OrderRow row) return;
        LoadOrderDetails(row.Id);
    }

    private void LoadOrderDetails(int orderId)
    {
        try
        {
            using var db = new dbaContext();
            var rows = db.OrdersImports.Where(x => x.IdOrder == orderId)
                .Include(x => x.StockItemsImport).ThenInclude(x => x.NameNavigation)
                .ThenInclude(x => x.NameNavigation)
                .Include(x => x.StockItemsImport).ThenInclude(x => x.SizeNavigation)
                .AsEnumerable().Select(x => new OrderLineRow
                {
                    OrderId = x.IdOrder,
                    ProductId = x.NameProd,
                    SizeId = x.Size,
                    Model = x.StockItemsImport?.NameNavigation?.NameNavigation?.NameProd ?? x.NameProd.ToString(),
                    Size = x.StockItemsImport?.SizeNavigation?.Size,
                    Quantity = x.Colvo ?? 0,
                    Price = x.Priceforich ?? 0,
                    Sum = (x.Colvo ?? 0) * (x.Priceforich ?? 0)
                }).ToList();

            GridData.ItemsSource = rows;
            GridData.Columns.Clear();
            GridData.AutoGenerateColumns = true;
            detailsMode = true;
            currentOrderId = orderId;
            PageTitle($"Состав заказа №{orderId}", "Для возврата к списку заказов нажмите «Заказы»");
            UpdateAccess();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось открыть состав заказа: " + ex.Message);
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (!CanManageOrders) return;
        try
        {
            using var db = new dbaContext();
            if (detailsMode && GridData.SelectedItem is OrderLineRow line)
            {
                var item = db.OrdersImports.FirstOrDefault(x =>
                    x.IdOrder == line.OrderId && x.NameProd == line.ProductId && x.Size == line.SizeId);
                if (item == null) return;
                var stock = db.StockItemsImports.FirstOrDefault(x => x.Name == item.NameProd && x.Size == item.Size);
                if (stock != null) stock.Stock = (stock.Stock ?? 0) + (item.Colvo ?? 0);
                db.OrdersImports.Remove(item);
                db.SaveChanges();
                if (activeOrderId == line.OrderId) activeOrderId = null;
                if (!db.OrdersImports.Any(x => x.IdOrder == line.OrderId)) Orders_Click(sender, e);
                else LoadOrderDetails(line.OrderId);
            }
            else if (GridData.SelectedItem is OrderRow order)
            {
                var items = db.OrdersImports.Where(x => x.IdOrder == order.Id).ToList();
                foreach (var item in items)
                {
                    var stock = db.StockItemsImports.FirstOrDefault(x => x.Name == item.NameProd && x.Size == item.Size);
                    if (stock != null) stock.Stock = (stock.Stock ?? 0) + (item.Colvo ?? 0);
                }
                db.OrdersImports.RemoveRange(items);
                db.SaveChanges();
                if (activeOrderId == order.Id) activeOrderId = null;
                Orders_Click(sender, e);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось удалить заказ: " + ex.Message);
        }
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (!IsAdmin || !detailsMode || GridData.SelectedItem is not OrderLineRow line) return;
        var input = Microsoft.VisualBasic.Interaction.InputBox(
            "Введите новое количество пар для выбранной позиции:", "Изменение заказа", line.Quantity.ToString());
        if (!int.TryParse(input, out int newQuantity) || newQuantity <= 0) return;

        try
        {
            using var db = new dbaContext();
            var item = db.OrdersImports.FirstOrDefault(x =>
                x.IdOrder == line.OrderId && x.NameProd == line.ProductId && x.Size == line.SizeId);
            if (item == null) return;
            var stock = db.StockItemsImports.FirstOrDefault(x => x.Name == item.NameProd && x.Size == item.Size);
            int difference = newQuantity - (item.Colvo ?? 0);
            if (difference > 0 && (stock?.Stock ?? 0) < difference)
            {
                MessageBox.Show("Недостаточно товара на складе.");
                return;
            }
            if (stock != null) stock.Stock = (stock.Stock ?? 0) - difference;
            item.Colvo = newQuantity;
            db.SaveChanges();
            LoadOrderDetails(line.OrderId);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось изменить заказ: " + ex.Message);
        }
    }

    private sealed class CatalogRow
    {
        public int ProductId { get; init; }
        public int SizeId { get; init; }
        public string Model { get; init; } = "";
        public double? Size { get; init; }
        public int Available { get; init; }
        public int TotalAvailable { get; init; }
        public decimal? Price { get; init; }
        public string? Category { get; init; }
        public string? Country { get; init; }
        public ImageSource? Image { get; init; }
    }

    private sealed class OrderRow
    {
        public int Id { get; init; }
        public DateTime? Date { get; init; }
        public string Customer { get; init; } = "";
        public int Positions { get; init; }
        public decimal Total { get; init; }
    }

    private sealed class OrderLineRow
    {
        [System.ComponentModel.Browsable(false)]
        public int OrderId { get; init; }
        [System.ComponentModel.Browsable(false)]
        public int ProductId { get; init; }
        [System.ComponentModel.Browsable(false)]
        public int SizeId { get; init; }
        public string Model { get; init; } = "";
        public double? Size { get; init; }
        public int Quantity { get; init; }
        public decimal Price { get; init; }
        public decimal Sum { get; init; }
    }
}
