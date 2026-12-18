using System;
using System.Collections.Generic;
using System.Linq;

namespace Daireaux.Models
{
    public enum FieldType
    {
        Text,
        MultiLineText,
        Integer,
        Decimal,
        /// <summary>Booleano guardado como 0/1 (así lo guarda Grocy en casi todas las tablas).</summary>
        Flag,
        /// <summary>Booleano enviado como true/false (endpoints que lo exigen, p. ej. /stock/entry).</summary>
        JsonBool,
        Date,
        Lookup,
        Choice
    }

    public class Choice
    {
        public string Value { get; set; }
        public string Label { get; set; }
        public Choice(string value, string label) { Value = value; Label = label; }
        public override string ToString() { return Label; }
    }

    public class FieldDefinition
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public FieldType Type { get; set; }
        public bool Required { get; set; }
        /// <summary>Entidad de Grocy de la que salen las opciones (para Lookup).</summary>
        public string LookupEntity { get; set; }
        public List<Choice> Choices { get; set; }
        public string Help { get; set; }
        /// <summary>Valor inicial al crear (texto, número o bool).</summary>
        public object Default { get; set; }
        /// <summary>Versión mayor mínima de Grocy que tiene este campo.</summary>
        public int MinVersion { get; set; }
        /// <summary>Versión mayor máxima de Grocy que tiene este campo (0 = sin límite).</summary>
        public int MaxVersion { get; set; }

        public bool IsSupported(int grocyMajorVersion)
        {
            if (MinVersion > 0 && grocyMajorVersion < MinVersion) return false;
            if (MaxVersion > 0 && grocyMajorVersion > MaxVersion) return false;
            return true;
        }
    }

    public class EntityDefinition
    {
        /// <summary>Nombre de la entidad en /api/objects/{entity}.</summary>
        public string Entity { get; set; }
        public string Title { get; set; }
        public string Singular { get; set; }
        public string Glyph { get; set; }
        public List<FieldDefinition> Fields { get; set; }
        /// <summary>Campo que se muestra como subtítulo en las listas.</summary>
        public string SubtitleKey { get; set; }
        /// <summary>Si es false, no aparece en la pantalla "administrar".</summary>
        public bool ShowInManage { get; set; }

        public EntityDefinition()
        {
            Fields = new List<FieldDefinition>();
            ShowInManage = true;
            SubtitleKey = "description";
        }
    }

    /// <summary>Definición de los formularios de cada entidad de Grocy.</summary>
    public static class EntityCatalog
    {
        static FieldDefinition Name() { return new FieldDefinition { Key = "name", Label = "Nombre", Type = FieldType.Text, Required = true }; }
        static FieldDefinition Description(bool multiline = true) { return new FieldDefinition { Key = "description", Label = "Descripción", Type = multiline ? FieldType.MultiLineText : FieldType.Text }; }

        public static readonly EntityDefinition Products = new EntityDefinition
        {
            Entity = "products",
            Title = "productos",
            Singular = "producto",
            Glyph = "\uE7BF",
            SubtitleKey = null,
            Fields = new List<FieldDefinition>
            {
                Name(),
                new FieldDefinition { Key = "active", Label = "Activo", Type = FieldType.Flag, Default = true, MinVersion = 3 },
                Description(),
                new FieldDefinition { Key = "location_id", Label = "Ubicación por defecto", Type = FieldType.Lookup, LookupEntity = "locations", Required = true },
                new FieldDefinition { Key = "default_consume_location_id", Label = "Ubicación de consumo por defecto", Type = FieldType.Lookup, LookupEntity = "locations", MinVersion = 4 },
                new FieldDefinition { Key = "shopping_location_id", Label = "Tienda por defecto", Type = FieldType.Lookup, LookupEntity = "shopping_locations" },
                new FieldDefinition { Key = "product_group_id", Label = "Grupo", Type = FieldType.Lookup, LookupEntity = "product_groups" },
                new FieldDefinition { Key = "qu_id_stock", Label = "Unidad de stock", Type = FieldType.Lookup, LookupEntity = "quantity_units", Required = true },
                new FieldDefinition { Key = "qu_id_purchase", Label = "Unidad de compra", Type = FieldType.Lookup, LookupEntity = "quantity_units", Required = true },
                new FieldDefinition { Key = "qu_factor_purchase_to_stock", Label = "Factor compra → stock", Type = FieldType.Decimal, Default = 1.0, MaxVersion = 3,
                                      Help = "Cuántas unidades de stock hay en una unidad de compra." },
                new FieldDefinition { Key = "qu_id_consume", Label = "Unidad de consumo", Type = FieldType.Lookup, LookupEntity = "quantity_units", Required = true, MinVersion = 4 },
                new FieldDefinition { Key = "qu_id_price", Label = "Unidad de precio", Type = FieldType.Lookup, LookupEntity = "quantity_units", Required = true, MinVersion = 4 },
                new FieldDefinition { Key = "min_stock_amount", Label = "Stock mínimo", Type = FieldType.Decimal, Default = 0.0 },
                new FieldDefinition { Key = "default_best_before_days", Label = "Días hasta el vencimiento", Type = FieldType.Integer, Default = 0,
                                      Help = "0 = sin fecha por defecto, -1 = no vence." },
                new FieldDefinition { Key = "default_best_before_days_after_open", Label = "Días hasta el vencimiento una vez abierto", Type = FieldType.Integer, Default = 0 },
                new FieldDefinition { Key = "default_best_before_days_after_freezing", Label = "Días de vencimiento al congelar", Type = FieldType.Integer, Default = 0, MinVersion = 3 },
                new FieldDefinition { Key = "default_best_before_days_after_thawing", Label = "Días de vencimiento al descongelar", Type = FieldType.Integer, Default = 0, MinVersion = 3 },
                new FieldDefinition { Key = "treat_opened_as_out_of_stock", Label = "Tratar los abiertos como sin stock", Type = FieldType.Flag, Default = true },
                new FieldDefinition { Key = "should_not_be_frozen", Label = "No se debe congelar", Type = FieldType.Flag, Default = false, MinVersion = 3 },
                new FieldDefinition { Key = "cumulate_min_stock_amount_of_sub_products", Label = "Sumar el stock mínimo de subproductos", Type = FieldType.Flag, Default = false, MinVersion = 3 },
                new FieldDefinition { Key = "parent_product_id", Label = "Producto padre", Type = FieldType.Lookup, LookupEntity = "products" },
                new FieldDefinition { Key = "calories", Label = "Calorías (kcal por unidad de stock)", Type = FieldType.Decimal, MinVersion = 3 }
            }
        };

        public static readonly EntityDefinition Locations = new EntityDefinition
        {
            Entity = "locations",
            Title = "ubicaciones",
            Singular = "ubicación",
            Glyph = "\uE707",
            Fields = new List<FieldDefinition>
            {
                Name(),
                Description(),
                new FieldDefinition { Key = "is_freezer", Label = "Es un freezer", Type = FieldType.Flag, Default = false, MinVersion = 3 }
            }
        };

        public static readonly EntityDefinition QuantityUnits = new EntityDefinition
        {
            Entity = "quantity_units",
            Title = "unidades",
            Singular = "unidad",
            Glyph = "\uE9E9",
            SubtitleKey = "name_plural",
            Fields = new List<FieldDefinition>
            {
                Name(),
                new FieldDefinition { Key = "name_plural", Label = "Nombre en plural", Type = FieldType.Text },
                Description()
            }
        };

        public static readonly EntityDefinition ProductGroups = new EntityDefinition
        {
            Entity = "product_groups",
            Title = "grupos de productos",
            Singular = "grupo",
            Glyph = "\uE8FD",
            Fields = new List<FieldDefinition> { Name(), Description() }
        };

        public static readonly EntityDefinition ShoppingLocations = new EntityDefinition
        {
            Entity = "shopping_locations",
            Title = "tiendas",
            Singular = "tienda",
            Glyph = "\uE719",
            Fields = new List<FieldDefinition> { Name(), Description() }
        };

        public static readonly EntityDefinition ShoppingLists = new EntityDefinition
        {
            Entity = "shopping_lists",
            Title = "listas de compras",
            Singular = "lista de compras",
            Glyph = "\uE14C",
            Fields = new List<FieldDefinition> { Name(), Description() }
        };

        public static readonly EntityDefinition ShoppingListItems = new EntityDefinition
        {
            Entity = "shopping_list",
            Title = "elementos de la lista",
            Singular = "elemento",
            ShowInManage = false,
            SubtitleKey = "note",
            Fields = new List<FieldDefinition>
            {
                new FieldDefinition { Key = "shopping_list_id", Label = "Lista", Type = FieldType.Lookup, LookupEntity = "shopping_lists", Required = true, Default = 1 },
                new FieldDefinition { Key = "product_id", Label = "Producto", Type = FieldType.Lookup, LookupEntity = "products" },
                new FieldDefinition { Key = "amount", Label = "Cantidad", Type = FieldType.Decimal, Required = true, Default = 1.0 },
                new FieldDefinition { Key = "note", Label = "Nota", Type = FieldType.MultiLineText },
                new FieldDefinition { Key = "done", Label = "Comprado", Type = FieldType.Flag, Default = false }
            }
        };

        public static readonly EntityDefinition TaskCategories = new EntityDefinition
        {
            Entity = "task_categories",
            Title = "categorías de tareas",
            Singular = "categoría",
            Glyph = "\uE8EC",
            Fields = new List<FieldDefinition> { Name(), Description() }
        };

        public static readonly EntityDefinition Tasks = new EntityDefinition
        {
            Entity = "tasks",
            Title = "tareas",
            Singular = "tarea",
            Glyph = "\uE73A",
            SubtitleKey = "due_date",
            Fields = new List<FieldDefinition>
            {
                Name(),
                Description(),
                new FieldDefinition { Key = "due_date", Label = "Fecha límite", Type = FieldType.Date },
                new FieldDefinition { Key = "category_id", Label = "Categoría", Type = FieldType.Lookup, LookupEntity = "task_categories" },
                new FieldDefinition { Key = "done", Label = "Completada", Type = FieldType.Flag, Default = false }
            }
        };

        public static readonly EntityDefinition Chores = new EntityDefinition
        {
            Entity = "chores",
            Title = "quehaceres",
            Singular = "quehacer",
            Glyph = "\uE787",
            SubtitleKey = "period_type",
            Fields = new List<FieldDefinition>
            {
                Name(),
                Description(),
                new FieldDefinition
                {
                    Key = "period_type", Label = "Frecuencia", Type = FieldType.Choice, Required = true, Default = "manually",
                    Choices = new List<Choice>
                    {
                        new Choice("manually", "Manual"),
                        new Choice("dynamic-regular", "Cada N días desde la última vez"),
                        new Choice("hourly", "Cada N horas"),
                        new Choice("daily", "Diaria"),
                        new Choice("weekly", "Semanal"),
                        new Choice("monthly", "Mensual"),
                        new Choice("yearly", "Anual")
                    },
                    Help = "Semanal: indicá los días abajo. Mensual: el día del mes va en \"Días\"."
                },
                new FieldDefinition { Key = "period_days", Label = "Días / horas", Type = FieldType.Integer, Default = 0 },
                new FieldDefinition { Key = "period_interval", Label = "Repetir cada (intervalo)", Type = FieldType.Integer, Default = 1, MinVersion = 3 },
                new FieldDefinition { Key = "period_config", Label = "Días de la semana", Type = FieldType.Text,
                                      Help = "Solo para semanal, en inglés y separados por coma: monday,thursday" },
                new FieldDefinition { Key = "start_date", Label = "Fecha de inicio", Type = FieldType.Date, MinVersion = 3 },
                new FieldDefinition { Key = "track_date_only", Label = "Registrar solo la fecha (sin hora)", Type = FieldType.Flag, Default = false },
                new FieldDefinition { Key = "rollover", Label = "Pasar al día siguiente si no se hizo", Type = FieldType.Flag, Default = false },
                new FieldDefinition { Key = "consume_product_on_execution", Label = "Consumir un producto al hacerlo", Type = FieldType.Flag, Default = false },
                new FieldDefinition { Key = "product_id", Label = "Producto a consumir", Type = FieldType.Lookup, LookupEntity = "products" },
                new FieldDefinition { Key = "product_amount", Label = "Cantidad a consumir", Type = FieldType.Decimal }
            }
        };

        public static readonly EntityDefinition Batteries = new EntityDefinition
        {
            Entity = "batteries",
            Title = "baterías",
            Singular = "batería",
            Glyph = "\uE83F",
            SubtitleKey = "used_in",
            Fields = new List<FieldDefinition>
            {
                Name(),
                Description(false),
                new FieldDefinition { Key = "used_in", Label = "Se usa en", Type = FieldType.Text },
                new FieldDefinition { Key = "charge_interval_days", Label = "Recargar cada (días)", Type = FieldType.Integer, Default = 0, Help = "0 = sin recordatorio." },
                new FieldDefinition { Key = "active", Label = "Activa", Type = FieldType.Flag, Default = true, MinVersion = 3 }
            }
        };

        public static readonly EntityDefinition Equipment = new EntityDefinition
        {
            Entity = "equipment",
            Title = "equipos",
            Singular = "equipo",
            Glyph = "\uE7F4",
            Fields = new List<FieldDefinition> { Name(), Description() }
        };

        public static readonly EntityDefinition ProductBarcodes = new EntityDefinition
        {
            Entity = "product_barcodes",
            Title = "códigos de barras",
            Singular = "código de barras",
            ShowInManage = false,
            SubtitleKey = "note",
            Fields = new List<FieldDefinition>
            {
                new FieldDefinition { Key = "barcode", Label = "Código", Type = FieldType.Text, Required = true },
                new FieldDefinition { Key = "product_id", Label = "Producto", Type = FieldType.Lookup, LookupEntity = "products", Required = true },
                new FieldDefinition { Key = "qu_id", Label = "Unidad", Type = FieldType.Lookup, LookupEntity = "quantity_units" },
                new FieldDefinition { Key = "amount", Label = "Cantidad", Type = FieldType.Decimal },
                new FieldDefinition { Key = "shopping_location_id", Label = "Tienda", Type = FieldType.Lookup, LookupEntity = "shopping_locations" },
                new FieldDefinition { Key = "note", Label = "Nota", Type = FieldType.Text }
            }
        };

        /// <summary>Entrada de stock: se edita con PUT /stock/entry/{id}, no con /objects.</summary>
        public static readonly EntityDefinition StockEntries = new EntityDefinition
        {
            Entity = "stock",
            Title = "entradas de stock",
            Singular = "entrada de stock",
            ShowInManage = false,
            Fields = new List<FieldDefinition>
            {
                new FieldDefinition { Key = "amount", Label = "Cantidad", Type = FieldType.Decimal, Required = true },
                new FieldDefinition { Key = "best_before_date", Label = "Vencimiento", Type = FieldType.Date, Help = "Sin fecha = no vence." },
                new FieldDefinition { Key = "location_id", Label = "Ubicación", Type = FieldType.Lookup, LookupEntity = "locations", Required = true },
                new FieldDefinition { Key = "shopping_location_id", Label = "Tienda", Type = FieldType.Lookup, LookupEntity = "shopping_locations" },
                new FieldDefinition { Key = "price", Label = "Precio", Type = FieldType.Decimal },
                new FieldDefinition { Key = "purchased_date", Label = "Fecha de compra", Type = FieldType.Date },
                new FieldDefinition { Key = "open", Label = "Abierto", Type = FieldType.JsonBool },
                new FieldDefinition { Key = "note", Label = "Nota", Type = FieldType.Text, MinVersion = 3 }
            }
        };

        public static readonly List<EntityDefinition> All = new List<EntityDefinition>
        {
            Products, Locations, QuantityUnits, ProductGroups, ShoppingLocations, ShoppingLists,
            Tasks, TaskCategories, Chores, Batteries, Equipment,
            ShoppingListItems, ProductBarcodes, StockEntries
        };

        public static EntityDefinition Get(string entity)
        {
            return All.FirstOrDefault(e => e.Entity == entity);
        }
    }
}
