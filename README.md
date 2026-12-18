# Daireaux

Cliente de [Grocy](https://grocy.info) para **Windows 10 Mobile** (app UWP en C#/XAML).

## Qué hace

- **Stock**: lista de productos en stock con cantidad, ubicación y vencimiento
  (rojo = vencido, naranja = vence en 5 días o menos). Búsqueda por nombre.
  Tocá un producto para ver el detalle; mantené apretado para consumir, abrir,
  comprar o mandarlo a la lista de compras.
- **Detalle de producto**: stock, abiertos, próximo vencimiento, ubicación,
  última compra/uso y precios. Acciones: consumir (con opción "se echó a perder"),
  marcar abierto, comprar (con fecha de vencimiento y precio) y agregar a la lista.
- **Compras**: lista de compras (con selector si tenés varias listas). Tocá un
  elemento para marcarlo como comprado; mantené apretado para eliminarlo o para
  "comprar y agregar al stock". Botón + para agregar un producto o una nota libre.
  Desde el menú "…": agregar productos faltantes (bajo el stock mínimo) y quitar
  los ya comprados.
- **Tareas**: tareas pendientes ordenadas por fecha; tocá una para completarla.
  Mantené apretado para editarla o eliminarla; + para crear una.
- **Quehaceres**: próximos quehaceres; tocá uno para registrar que se hizo.
  Mantené apretado para editarlo o eliminarlo; + para crear uno.
- **Administrar** (menú "…"): alta, edición y baja de productos, ubicaciones,
  unidades, grupos de productos, tiendas, listas de compras, tareas, categorías
  de tareas, quehaceres, baterías y equipos. Los formularios solo muestran los
  campos que existen en tu versión de Grocy.
- **Detalle de producto**: además de las acciones de stock, permite editar o
  borrar el producto, editar cada entrada de stock (cantidad, vencimiento,
  ubicación, precio, abierto), consumir o tirar una entrada puntual y administrar
  sus códigos de barras.
- **Escáner** (cámara):
  - QR de la API key: en la pantalla de conexión, "Escanear el QR de la API key".
    Lee el QR que muestra Grocy en *Administrar claves de API* y completa la
    dirección y la clave.
  - Códigos de barras: botón "escanear" en *stock* (abre el producto) y en
    *compras* (lo agrega a la lista). Si el código no existe, ofrece crear el
    producto o asignarle el código a uno existente.
  - Usa [ZXing.Net](https://github.com/micjahn/ZXing.Net), que trae una build
    UWP sin dependencias compatible con Windows 10 Mobile. Si la cámara no
    enfoca, tocá la imagen; también se puede escribir el código a mano.

La API key se guarda en el `PasswordVault` de Windows; la dirección del servidor,
en la configuración local de la app.

## Requisitos

- Windows 10 Mobile **1607 (build 14393)** o posterior. Probado contra la API
  de Grocy 3.x/4.x.
- Para compilar: **Visual Studio 2019** (o 2022) con la carga de trabajo
  *Desarrollo de la Plataforma universal de Windows* y el **Windows 10 SDK
  10.0.17763**. La compilación ARM (la de los Lumia) necesita las herramientas
  de compilación ARM para UWP.

## Compilar e instalar en el teléfono

1. Abrí `Daireaux.sln` en Visual Studio.
2. Elegí la configuración **Release | ARM**.
3. En el teléfono: *Configuración › Actualización y seguridad › Para programadores*
   → activá **Modo de programador** y **Detección de dispositivos**.
4. Opción A, por USB: conectá el teléfono, elegí **Dispositivo** como destino
   y ejecutá (F5 / Ctrl+F5).
5. Opción B, con paquete: *Proyecto › Publicar › Crear paquetes de la aplicación*
   → *Instalación de prueba* (sideloading), arquitectura **ARM**, configuración
   **Release**. El paquete se firma con el certificado de prueba del repo
   (`Daireaux/Daireaux_TemporaryKey.pfx`, sin contraseña, `CN=Max`).
   Después instalalo con el *Portal de dispositivos* del teléfono
   (*Apps › Instalar aplicación*): elegí el `.appx`/`.appxbundle`, en
   **Certificado** subí `Daireaux/Daireaux_TemporaryKey.cer` y agregá las
   dependencias de la carpeta `Dependencies\ARM`. También sirve `WinAppDeployCmd`.

> El certificado es solo de prueba. Si preferís uno propio, en Visual Studio
> abrí `Package.appxmanifest` › *Empaquetado* › *Elegir certificado* › *Crear*;
> el nombre del publicador tiene que seguir siendo `CN=Max` o cambiarlo también
> en el manifiesto.

## Configuración en la app

1. En Grocy, abrí el menú de usuario (arriba a la derecha) › **Administrar claves
   de API** y creá una.
2. En la app, ingresá la dirección del servidor (por ejemplo
   `http://192.168.0.10:9283` o `https://grocy.midominio.com`) y pegá la API key.
   No hace falta agregar `/api`.

### Sobre HTTPS en Windows 10 Mobile

El teléfono tiene un almacén de certificados viejo y no soporta TLS 1.3. Si tu
servidor usa un certificado autofirmado o una cadena que el teléfono no reconoce,
activá **"Aceptar certificados HTTPS no confiables"** en la pantalla de conexión,
o usá HTTP dentro de tu red local.

## Estructura

```
Daireaux/
  App.xaml(.cs)            Arranque, navegación y botón Atrás
  Models/GrocyModels.cs    Modelos de la API (Newtonsoft.Json)
  Models/EntityDefinitions.cs  Campos de los formularios de cada entidad
  Services/GrocyClient.cs  Cliente HTTP de la API REST de Grocy
  Services/SettingsService.cs  URL + API key (PasswordVault)
  Helpers/                 Formato de fechas/cantidades, diálogos, acciones de stock
  Converters/              Colores según vencimiento
  Views/                   SetupPage, MainPage (Pivot), ProductPage, ManagePage,
                           EntityListPage/EntityEditPage (CRUD genérico), ScannerPage
```
