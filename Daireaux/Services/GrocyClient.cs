using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Daireaux.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Windows.Security.Cryptography.Certificates;
using Windows.Web;
using Windows.Web.Http;
using Windows.Web.Http.Filters;
using Windows.Web.Http.Headers;

namespace Daireaux.Services
{
    /// <summary>
    /// Cliente mínimo para la API REST de Grocy (https://demo.grocy.info/api).
    /// Usa Windows.Web.Http porque permite ignorar certificados autofirmados,
    /// algo común en servidores Grocy caseros.
    /// </summary>
    public sealed class GrocyClient : IDisposable
    {
        static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

        static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            DateParseHandling = DateParseHandling.None,
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            // Distintas versiones de Grocy devuelven tipos distintos (por ejemplo
            // "1" en vez de 1, o "" en vez de null). Si un campo no se puede
            // convertir se deja con su valor por defecto en lugar de fallar.
            Error = (sender, args) => { args.ErrorContext.Handled = true; }
        };

        readonly HttpClient _http;
        readonly Uri _baseUri;

        public Uri BaseUri { get { return _baseUri; } }

        public GrocyClient(string serverUrl, string apiKey, bool ignoreCertificateErrors)
        {
            _baseUri = BuildApiUri(serverUrl);

            var filter = new HttpBaseProtocolFilter();
            // Sin esto Windows.Web.Http devuelve respuestas cacheadas y la lista no se actualiza.
            filter.CacheControl.ReadBehavior = HttpCacheReadBehavior.MostRecent;
            filter.CacheControl.WriteBehavior = HttpCacheWriteBehavior.NoCache;
            filter.AllowUI = false;
            if (ignoreCertificateErrors)
            {
                filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Untrusted);
                filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Expired);
                filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.InvalidName);
                filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.IncompleteChain);
            }

            _http = new HttpClient(filter);
            _http.DefaultRequestHeaders.Accept.Add(new HttpMediaTypeWithQualityHeaderValue("application/json"));
            _http.DefaultRequestHeaders.Add("GROCY-API-KEY", apiKey ?? string.Empty);
        }

        /// <summary>
        /// Normaliza lo que escribe el usuario: "grocy.local" -> "http://grocy.local/api/".
        /// </summary>
        public static Uri BuildApiUri(string serverUrl)
        {
            if (string.IsNullOrWhiteSpace(serverUrl))
                throw new GrocyException("Ingresá la dirección del servidor.");

            var url = serverUrl.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "http://" + url;
            }

            url = url.TrimEnd('/');
            if (!url.EndsWith("/api", StringComparison.OrdinalIgnoreCase))
                url += "/api";
            url += "/";

            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
                throw new GrocyException("La dirección del servidor no es válida.");
            return uri;
        }

        // ---------------------------------------------------------------- Sistema

        public Task<SystemInfo> GetSystemInfoAsync()
        {
            return GetAsync<SystemInfo>("system/info");
        }

        // ---------------------------------------------------------------- Objetos genéricos

        public Task<List<Product>> GetProductsAsync()
        {
            return GetAsync<List<Product>>("objects/products?order=name");
        }

        public Task<List<QuantityUnit>> GetQuantityUnitsAsync()
        {
            return GetAsync<List<QuantityUnit>>("objects/quantity_units");
        }

        public Task<List<Location>> GetLocationsAsync()
        {
            return GetAsync<List<Location>>("objects/locations");
        }

        // ---------------------------------------------------------------- Stock

        public Task<List<StockItem>> GetStockAsync()
        {
            return GetAsync<List<StockItem>>("stock");
        }

        public Task<ProductDetails> GetProductDetailsAsync(int productId)
        {
            return GetAsync<ProductDetails>("stock/products/" + productId);
        }

        public Task AddStockAsync(int productId, double amount, string bestBeforeDate, double? price)
        {
            var body = new Dictionary<string, object>
            {
                { "amount", amount },
                { "transaction_type", "purchase" }
            };
            if (!string.IsNullOrEmpty(bestBeforeDate)) body["best_before_date"] = bestBeforeDate;
            if (price.HasValue) body["price"] = price.Value;
            return SendAsync(HttpMethod.Post, "stock/products/" + productId + "/add", body);
        }

        public Task ConsumeStockAsync(int productId, double amount, bool spoiled)
        {
            var body = new Dictionary<string, object>
            {
                { "amount", amount },
                { "spoiled", spoiled },
                { "transaction_type", "consume" }
            };
            return SendAsync(HttpMethod.Post, "stock/products/" + productId + "/consume", body);
        }

        public Task OpenStockAsync(int productId, double amount)
        {
            var body = new Dictionary<string, object> { { "amount", amount } };
            return SendAsync(HttpMethod.Post, "stock/products/" + productId + "/open", body);
        }

        // ---------------------------------------------------------------- Lista de compras

        public Task<List<ShoppingListItem>> GetShoppingListItemsAsync()
        {
            return GetAsync<List<ShoppingListItem>>("objects/shopping_list");
        }

        public Task<List<ShoppingList>> GetShoppingListsAsync()
        {
            return GetAsync<List<ShoppingList>>("objects/shopping_lists");
        }

        public Task AddProductToShoppingListAsync(int productId, double amount, string note, int listId)
        {
            var body = new Dictionary<string, object>
            {
                { "product_id", productId },
                { "product_amount", amount },
                { "list_id", listId }
            };
            if (!string.IsNullOrWhiteSpace(note)) body["note"] = note;
            return SendAsync(HttpMethod.Post, "stock/shoppinglist/add-product", body);
        }

        public Task AddNoteToShoppingListAsync(string note, double amount, int listId)
        {
            var body = new Dictionary<string, object>
            {
                { "note", note },
                { "amount", amount },
                { "shopping_list_id", listId }
            };
            return SendAsync(HttpMethod.Post, "objects/shopping_list", body);
        }

        public Task SetShoppingListItemDoneAsync(int itemId, bool done)
        {
            var body = new Dictionary<string, object> { { "done", done ? 1 : 0 } };
            return SendAsync(HttpMethod.Put, "objects/shopping_list/" + itemId, body);
        }

        public Task DeleteShoppingListItemAsync(int itemId)
        {
            return SendAsync(HttpMethod.Delete, "objects/shopping_list/" + itemId, null);
        }

        public Task AddMissingProductsToShoppingListAsync(int listId)
        {
            var body = new Dictionary<string, object> { { "list_id", listId } };
            return SendAsync(HttpMethod.Post, "stock/shoppinglist/add-missing-products", body);
        }

        // ---------------------------------------------------------------- Quehaceres y tareas

        public Task<List<Chore>> GetChoresAsync()
        {
            return GetAsync<List<Chore>>("chores");
        }

        public Task ExecuteChoreAsync(int choreId)
        {
            return SendAsync(HttpMethod.Post, "chores/" + choreId + "/execute", new Dictionary<string, object>());
        }

        public Task<List<GrocyTask>> GetTasksAsync()
        {
            return GetAsync<List<GrocyTask>>("tasks");
        }

        public Task CompleteTaskAsync(int taskId)
        {
            return SendAsync(HttpMethod.Post, "tasks/" + taskId + "/complete", new Dictionary<string, object>());
        }

        // ---------------------------------------------------------------- CRUD genérico (/objects)

        public Task<List<JObject>> GetObjectsAsync(string entity, string query = null, string order = null)
        {
            var path = "objects/" + entity;
            var args = new List<string>();
            if (!string.IsNullOrEmpty(query)) args.Add("query%5B%5D=" + Uri.EscapeDataString(query));
            if (!string.IsNullOrEmpty(order)) args.Add("order=" + Uri.EscapeDataString(order));
            if (args.Count > 0) path += "?" + string.Join("&", args);
            return GetAsync<List<JObject>>(path);
        }

        /// <summary>Un objeto cualquiera de la entidad, para saber qué campos tiene esta versión de Grocy.</summary>
        public async Task<JObject> GetSampleObjectAsync(string entity)
        {
            var list = await GetAsync<List<JObject>>("objects/" + entity + "?limit=1");
            return list != null && list.Count > 0 ? list[0] : null;
        }

        public Task<JObject> GetObjectAsync(string entity, int id)
        {
            return GetAsync<JObject>("objects/" + entity + "/" + id);
        }

        /// <summary>Crea un objeto y devuelve su id.</summary>
        public async Task<int?> CreateObjectAsync(string entity, JObject data)
        {
            var json = await SendAsync(HttpMethod.Post, "objects/" + entity, data);
            try
            {
                var result = JObject.Parse(json);
                var id = result["created_object_id"];
                if (id != null && id.Type != JTokenType.Null) return id.Value<int>();
            }
            catch (Exception) { }
            return null;
        }

        public Task UpdateObjectAsync(string entity, int id, JObject data)
        {
            return SendAsync(HttpMethod.Put, "objects/" + entity + "/" + id, data);
        }

        public Task DeleteObjectAsync(string entity, int id)
        {
            return SendAsync(HttpMethod.Delete, "objects/" + entity + "/" + id, null);
        }

        // ---------------------------------------------------------------- Entradas de stock y códigos de barras

        public Task<List<JObject>> GetStockEntriesAsync(int productId)
        {
            return GetAsync<List<JObject>>("stock/products/" + productId + "/entries");
        }

        public Task UpdateStockEntryAsync(int entryId, JObject data)
        {
            return SendAsync(HttpMethod.Put, "stock/entry/" + entryId, data);
        }

        public Task ConsumeStockEntryAsync(int productId, string stockId, double amount, bool spoiled)
        {
            var body = new Dictionary<string, object>
            {
                { "amount", amount },
                { "spoiled", spoiled },
                { "stock_entry_id", stockId },
                { "transaction_type", "consume" }
            };
            return SendAsync(HttpMethod.Post, "stock/products/" + productId + "/consume", body);
        }

        public Task<List<JObject>> GetProductBarcodesAsync(int productId)
        {
            return GetObjectsAsync("product_barcodes", "product_id=" + productId);
        }

        public Task AddProductBarcodeAsync(int productId, string barcode)
        {
            var data = new JObject { ["product_id"] = productId, ["barcode"] = barcode };
            return CreateObjectAsync("product_barcodes", data);
        }

        /// <summary>Busca un producto por código de barras. Devuelve null si no existe.</summary>
        public async Task<ProductDetails> GetProductByBarcodeAsync(string barcode)
        {
            try
            {
                return await GetAsync<ProductDetails>("stock/products/by-barcode/" + Uri.EscapeDataString(barcode));
            }
            catch (GrocyException ex) when (ex.StatusCode == 400 || ex.StatusCode == 404)
            {
                return null;
            }
        }

        // ---------------------------------------------------------------- HTTP

        async Task<T> GetAsync<T>(string path)
        {
            var json = await SendAsync(HttpMethod.Get, path, null);
            if (string.IsNullOrWhiteSpace(json)) return default(T);
            return JsonConvert.DeserializeObject<T>(json, JsonSettings);
        }

        async Task<string> SendAsync(HttpMethod method, string path, object body)
        {
            var uri = new Uri(_baseUri, path);
            using (var request = new HttpRequestMessage(method, uri))
            using (var cts = new CancellationTokenSource(Timeout))
            {
                if (body != null)
                {
                    var json = JsonConvert.SerializeObject(body);
                    request.Content = new HttpStringContent(json, Windows.Storage.Streams.UnicodeEncoding.Utf8, "application/json");
                }

                HttpResponseMessage response;
                try
                {
                    response = await _http.SendRequestAsync(request).AsTask(cts.Token);
                }
                catch (TaskCanceledException ex)
                {
                    throw new GrocyException("El servidor tardó demasiado en responder.", 0, ex);
                }
                catch (Exception ex)
                {
                    throw new GrocyException(DescribeNetworkError(ex), 0, ex);
                }

                using (response)
                {
                    var text = response.Content != null ? await response.Content.ReadAsStringAsync() : string.Empty;
                    if (response.IsSuccessStatusCode) return text;

                    var status = (int)response.StatusCode;
                    string message = null;
                    try
                    {
                        var error = JsonConvert.DeserializeObject<GrocyError>(text, JsonSettings);
                        if (error != null) message = error.ErrorMessage;
                    }
                    catch (Exception) { }

                    if (string.IsNullOrWhiteSpace(message))
                    {
                        if (status == 401) message = "La API key no es válida o no tiene permisos.";
                        else if (status == 404) message = "No se encontró el recurso. ¿La dirección apunta a un servidor Grocy?";
                        else message = "El servidor respondió con el error " + status + " (" + response.ReasonPhrase + ").";
                    }
                    throw new GrocyException(message, status);
                }
            }
        }

        static string DescribeNetworkError(Exception ex)
        {
            var status = WebError.GetStatus(ex.HResult);
            switch (status)
            {
                case WebErrorStatus.CertificateCommonNameIsIncorrect:
                case WebErrorStatus.CertificateExpired:
                case WebErrorStatus.CertificateContainsErrors:
                case WebErrorStatus.CertificateRevoked:
                case WebErrorStatus.CertificateIsInvalid:
                    return "El certificado HTTPS del servidor no es válido. Si usás un certificado propio, activá \"Aceptar certificados no confiables\".";
                case WebErrorStatus.HostNameNotResolved:
                    return "No se encontró el servidor. Revisá la dirección.";
                case WebErrorStatus.CannotConnect:
                case WebErrorStatus.ServerUnreachable:
                    return "No se pudo conectar con el servidor. ¿Estás en la misma red?";
                case WebErrorStatus.Timeout:
                    return "El servidor tardó demasiado en responder.";
                default:
                    return "Error de conexión: " + ex.Message;
            }
        }

        public void Dispose()
        {
            _http.Dispose();
        }
    }
}
