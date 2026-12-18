using System;
using System.Collections.Generic;
using Daireaux.Helpers;
using Newtonsoft.Json;
using Formatting = Daireaux.Helpers.Formatting;
using Windows.UI.Xaml;

namespace Daireaux.Models
{
    // Las fechas se reciben como texto (la API de Grocy usa "yyyy-MM-dd" y
    // "yyyy-MM-dd HH:mm:ss") y se interpretan en Helpers.Formatting.
    // Los enteros que pueden faltar se declaran como int? porque algunas versiones
    // de Grocy devuelven null o cadenas vacías.

    public class SystemInfo
    {
        [JsonProperty("grocy_version")] public GrocyVersion GrocyVersion { get; set; }
        [JsonProperty("php_version")] public string PhpVersion { get; set; }
        [JsonProperty("sqlite_version")] public string SqliteVersion { get; set; }
    }

    public class GrocyVersion
    {
        [JsonProperty("Version")] public string Version { get; set; }
        [JsonProperty("ReleaseDate")] public string ReleaseDate { get; set; }
    }

    public class Product
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("description")] public string Description { get; set; }
        [JsonProperty("location_id")] public int? LocationId { get; set; }
        [JsonProperty("qu_id_stock")] public int? QuIdStock { get; set; }
        [JsonProperty("qu_id_purchase")] public int? QuIdPurchase { get; set; }
        [JsonProperty("min_stock_amount")] public double MinStockAmount { get; set; }
        [JsonProperty("default_best_before_days")] public int DefaultBestBeforeDays { get; set; }
        [JsonProperty("product_group_id")] public int? ProductGroupId { get; set; }
        [JsonProperty("active")] public int? Active { get; set; }

        public override string ToString() { return Name; }
    }

    public class QuantityUnit
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("name_plural")] public string NamePlural { get; set; }

        public string For(double amount)
        {
            if (Math.Abs(amount - 1) > 0.0001 && !string.IsNullOrWhiteSpace(NamePlural))
                return NamePlural;
            return Name ?? string.Empty;
        }
    }

    public class Location
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
    }

    public class ShoppingList
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        public override string ToString() { return Name; }
    }

    public class StockItem
    {
        [JsonProperty("product_id")] public int ProductId { get; set; }
        [JsonProperty("amount")] public double Amount { get; set; }
        [JsonProperty("amount_aggregated")] public double AmountAggregated { get; set; }
        [JsonProperty("amount_opened")] public double AmountOpened { get; set; }
        [JsonProperty("best_before_date")] public string BestBeforeDate { get; set; }
        [JsonProperty("product")] public Product Product { get; set; }

        // Completado por la app con los datos de las unidades y ubicaciones.
        [JsonIgnore] public QuantityUnit Unit { get; set; }
        [JsonIgnore] public string LocationName { get; set; }

        [JsonIgnore] public string Name { get { return Product != null ? Product.Name : "#" + ProductId; } }

        [JsonIgnore]
        public string AmountText
        {
            get
            {
                var text = Formatting.Amount(Amount);
                if (Unit != null) text += " " + Unit.For(Amount);
                if (AmountOpened > 0) text += " (" + Formatting.Amount(AmountOpened) + " abierto" + (AmountOpened == 1 ? ")" : "s)");
                return text;
            }
        }

        [JsonIgnore] public DueState DueState { get { return Formatting.GetDueState(BestBeforeDate); } }
        [JsonIgnore] public string DueText { get { return Formatting.DueText(BestBeforeDate); } }
        [JsonIgnore] public Visibility DueVisibility { get { return string.IsNullOrEmpty(DueText) ? Visibility.Collapsed : Visibility.Visible; } }

        [JsonIgnore]
        public string Subtitle
        {
            get
            {
                var parts = new List<string>();
                parts.Add(AmountText);
                if (!string.IsNullOrEmpty(LocationName)) parts.Add(LocationName);
                return string.Join(" · ", parts);
            }
        }

        [JsonIgnore]
        public bool IsBelowMinimum
        {
            get { return Product != null && Product.MinStockAmount > 0 && Amount < Product.MinStockAmount; }
        }
    }

    public class ProductDetails
    {
        [JsonProperty("product")] public Product Product { get; set; }
        [JsonProperty("quantity_unit_stock")] public QuantityUnit QuantityUnitStock { get; set; }
        [JsonProperty("location")] public Location Location { get; set; }
        [JsonProperty("stock_amount")] public double? StockAmount { get; set; }
        [JsonProperty("stock_amount_opened")] public double? StockAmountOpened { get; set; }
        [JsonProperty("next_due_date")] public string NextDueDate { get; set; }
        [JsonProperty("last_purchased")] public string LastPurchased { get; set; }
        [JsonProperty("last_used")] public string LastUsed { get; set; }
        [JsonProperty("last_price")] public double? LastPrice { get; set; }
        [JsonProperty("avg_price")] public double? AveragePrice { get; set; }
        [JsonProperty("average_shelf_life_days")] public double? AverageShelfLifeDays { get; set; }
        [JsonProperty("spoil_rate_percent")] public double? SpoilRatePercent { get; set; }
    }

    public class ShoppingListItem
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("shopping_list_id")] public int? ShoppingListId { get; set; }
        [JsonProperty("product_id")] public int? ProductId { get; set; }
        [JsonProperty("note")] public string Note { get; set; }
        [JsonProperty("amount")] public double Amount { get; set; }
        [JsonProperty("done")] public int? Done { get; set; }
        [JsonProperty("qu_id")] public int? QuId { get; set; }

        [JsonIgnore] public Product Product { get; set; }
        [JsonIgnore] public QuantityUnit Unit { get; set; }

        [JsonIgnore] public bool IsDone { get { return Done.HasValue && Done.Value != 0; } }
        [JsonIgnore] public double ItemOpacity { get { return IsDone ? 0.45 : 1.0; } }

        [JsonIgnore]
        public string Title
        {
            get
            {
                if (Product != null) return Product.Name;
                if (!string.IsNullOrWhiteSpace(Note)) return Note;
                return ProductId.HasValue ? "#" + ProductId.Value : "(sin nombre)";
            }
        }

        [JsonIgnore]
        public string Subtitle
        {
            get
            {
                var text = Formatting.Amount(Amount);
                if (Unit != null) text += " " + Unit.For(Amount);
                if (Product != null && !string.IsNullOrWhiteSpace(Note)) text += " · " + Note;
                if (IsDone) text += " · comprado";
                return text;
            }
        }

        [JsonIgnore] public string CheckGlyph { get { return IsDone ? "\uE73A" : "\uE739"; } }
    }

    public class Chore
    {
        [JsonProperty("chore_id")] public int ChoreId { get; set; }
        [JsonProperty("chore_name")] public string ChoreName { get; set; }
        [JsonProperty("last_tracked_time")] public string LastTrackedTime { get; set; }
        [JsonProperty("next_estimated_execution_time")] public string NextEstimatedExecutionTime { get; set; }

        [JsonIgnore] public DueState DueState { get { return Formatting.GetDueState(NextEstimatedExecutionTime); } }

        [JsonIgnore]
        public string Subtitle
        {
            get
            {
                var next = Formatting.DueText(NextEstimatedExecutionTime);
                var last = Formatting.ShortDate(LastTrackedTime);
                var parts = new List<string>();
                parts.Add(string.IsNullOrEmpty(next) ? "Sin próxima fecha" : "Próxima: " + next);
                if (!string.IsNullOrEmpty(last)) parts.Add("Última: " + last);
                return string.Join(" · ", parts);
            }
        }
    }

    public class GrocyTask
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("description")] public string Description { get; set; }
        [JsonProperty("due_date")] public string DueDate { get; set; }
        [JsonProperty("done")] public int? Done { get; set; }
        [JsonProperty("category_id")] public int? CategoryId { get; set; }

        [JsonIgnore] public DueState DueState { get { return Formatting.GetDueState(DueDate); } }

        [JsonIgnore]
        public string Subtitle
        {
            get
            {
                var due = Formatting.DueText(DueDate);
                if (string.IsNullOrEmpty(due)) due = "Sin fecha límite";
                if (!string.IsNullOrWhiteSpace(Description))
                {
                    var d = Formatting.StripHtml(Description);
                    if (d.Length > 60) d = d.Substring(0, 60) + "…";
                    if (d.Length > 0) due += " · " + d;
                }
                return due;
            }
        }
    }

    public class GrocyError
    {
        [JsonProperty("error_message")] public string ErrorMessage { get; set; }
    }
}
