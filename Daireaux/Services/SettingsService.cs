using System;
using System.Linq;
using Windows.Security.Credentials;
using Windows.Storage;

namespace Daireaux.Services
{
    /// <summary>
    /// Guarda la URL del servidor en la configuración local y la API key en el
    /// PasswordVault de Windows (cifrado por el sistema).
    /// </summary>
    public static class SettingsService
    {
        const string ServerUrlKey = "ServerUrl";
        const string IgnoreCertKey = "IgnoreCertificateErrors";
        const string GrocyVersionKey = "GrocyVersion";
        const string VaultResource = "Daireaux.Grocy";
        const string VaultUser = "api-key";

        static ApplicationDataContainer Local { get { return ApplicationData.Current.LocalSettings; } }

        public static string ServerUrl
        {
            get { return Local.Values[ServerUrlKey] as string; }
            set { Local.Values[ServerUrlKey] = value; }
        }

        public static bool IgnoreCertificateErrors
        {
            get { var v = Local.Values[IgnoreCertKey]; return v is bool && (bool)v; }
            set { Local.Values[IgnoreCertKey] = value; }
        }

        /// <summary>Versión de Grocy informada por el servidor (p. ej. "4.2.0").</summary>
        public static string GrocyVersion
        {
            get { return Local.Values[GrocyVersionKey] as string; }
            set { Local.Values[GrocyVersionKey] = value; }
        }

        /// <summary>Versión mayor de Grocy; si no se conoce se asume 4.</summary>
        public static int GrocyMajorVersion
        {
            get
            {
                var v = GrocyVersion;
                int major;
                if (!string.IsNullOrEmpty(v) && int.TryParse(v.Split('.')[0], out major)) return major;
                return 4;
            }
        }

        public static string ApiKey
        {
            get
            {
                try
                {
                    var vault = new PasswordVault();
                    var credential = vault.FindAllByResource(VaultResource).FirstOrDefault();
                    if (credential == null) return null;
                    credential.RetrievePassword();
                    return credential.Password;
                }
                catch (Exception)
                {
                    // FindAllByResource lanza una excepción cuando no hay credenciales.
                    return null;
                }
            }
            set
            {
                var vault = new PasswordVault();
                try
                {
                    foreach (var c in vault.FindAllByResource(VaultResource)) vault.Remove(c);
                }
                catch (Exception) { }
                if (!string.IsNullOrEmpty(value))
                    vault.Add(new PasswordCredential(VaultResource, VaultUser, value));
            }
        }

        public static bool IsConfigured
        {
            get { return !string.IsNullOrWhiteSpace(ServerUrl) && !string.IsNullOrWhiteSpace(ApiKey); }
        }

        public static GrocyClient CreateClient()
        {
            return new GrocyClient(ServerUrl, ApiKey, IgnoreCertificateErrors);
        }

        public static void Clear()
        {
            Local.Values.Remove(ServerUrlKey);
            Local.Values.Remove(IgnoreCertKey);
            Local.Values.Remove(GrocyVersionKey);
            ApiKey = null;
        }
    }
}
