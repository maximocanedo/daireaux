using System.Linq;
using Daireaux.Models;
using Windows.UI.Xaml.Controls;

namespace Daireaux.Views
{
    /// <summary>Menú con todas las entidades que se pueden administrar.</summary>
    public sealed partial class ManagePage : Page
    {
        public ManagePage()
        {
            InitializeComponent();
            EntityList.ItemsSource = EntityCatalog.All.Where(d => d.ShowInManage).ToList();
        }

        void OnEntityClick(object sender, ItemClickEventArgs e)
        {
            var def = e.ClickedItem as EntityDefinition;
            if (def != null) Frame.Navigate(typeof(EntityListPage), def.Entity);
        }
    }
}
