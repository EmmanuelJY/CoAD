// Tema visual de la aplicación: estilos modernos propios (botones, campos, listas, pestañas, barras) con modo claro, oscuro o según Windows.
// Los estilos usan DynamicResource: al cambiar de tema solo se reemplazan los pinceles y todo se actualiza al momento.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace VinculosMetrado
{
    public static class Tema
    {
        public static readonly string[] Modos = { "Claro", "Oscuro", "Sistema" };
        public static bool Oscuro { get; private set; }
        public static string Modo { get; private set; } = "Claro";
        /// <summary>Se cambió el tema (para lo que se dibuja en código, como la vista de la partida).</summary>
        public static event Action Cambio;
        static bool cargado, suscrito;
        /// <summary>Dónde se ponen los estilos. Por defecto, los recursos de la aplicación WPF; un complemento (sin Application) pasa los de su panel.</summary>
        public static ResourceDictionary Destino;
        static ResourceDictionary Recursos => Destino ?? Application.Current?.Resources;

        static readonly Dictionary<string, (uint claro, uint oscuro)> Paleta = new Dictionary<string, (uint, uint)>
        {
            ["Fondo"] = (0xF3F4F6, 0x17191D),
            ["Superficie"] = (0xFFFFFF, 0x212429),
            ["Superficie2"] = (0xF7F8FA, 0x282C32),
            ["Campo"] = (0xFFFFFF, 0x1B1E22),
            ["Borde"] = (0xE1E4E8, 0x353A42),
            ["BordeFuerte"] = (0xB9C0C8, 0x56606B),
            ["Texto"] = (0x1F2328, 0xE6E8EB),
            ["Texto2"] = (0x5E6773, 0x9BA4AF),
            ["Acento"] = (0x0F6CBD, 0x4C9BFF),
            ["AcentoHover"] = (0x115EA3, 0x6AADFF),
            ["AcentoTexto"] = (0xFFFFFF, 0x0B1A2E),
            ["AcentoSuave"] = (0xE6F0FA, 0x1D3352),
            ["Hover"] = (0xEEF1F4, 0x2E333A),
            ["Presionado"] = (0xE2E6EB, 0x363C44),
            ["Seleccion"] = (0xDCEAFB, 0x23446B),
            ["Barra"] = (0xC5CBD3, 0x4A525C),
            ["BarraHover"] = (0x9AA3AE, 0x6A7480),
            ["Ok"] = (0x1F8A4C, 0x4CC38A),
            ["Apagado"] = (0x9AA3AE, 0x5E6773),
            // vista de la hoja: papel, cuadrícula y cabeceras como en Excel
            ["Papel"] = (0xFFFFFF, 0x1E2024),
            ["Cuadricula"] = (0xE2E2E2, 0x33373D),
            ["Cabecera"] = (0xEFF1F3, 0x26292E),
            ["TintaHoja"] = (0x000000, 0xE6E8EB),
            ["Medido"] = (0x1747C8, 0x7CB8FF),
        };

        public static void Aplicar(string modo)
        {
            Modo = Array.IndexOf(Modos, modo) >= 0 ? modo : "Claro";
            Oscuro = Modo == "Oscuro" || (Modo == "Sistema" && SistemaOscuro());
            var app = Application.Current;
            var r = Recursos;
            if (r == null) return;
            var disp = app?.Dispatcher ?? System.Windows.Threading.Dispatcher.CurrentDispatcher;
            foreach (var kv in Paleta)
            {
                var b = new SolidColorBrush(C(Oscuro ? kv.Value.oscuro : kv.Value.claro));
                b.Freeze();
                r[kv.Key] = b;
            }
            if (!cargado)
            {
                r.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Xaml));
                cargado = true;
            }
            if (!suscrito)
            {
                SystemEvents.UserPreferenceChanged += (a, e) =>
                {
                    if (Modo == "Sistema" && e.Category == UserPreferenceCategory.General)
                        disp.BeginInvoke(new Action(() => Aplicar("Sistema")));
                };
                suscrito = true;
            }
            if (app != null) foreach (Window w in app.Windows) BarraTitulo(w);
            Cambio?.Invoke();
        }

        public static Brush B(string clave) => Recursos?[clave] as Brush ?? Brushes.Gray;

        /// <summary>Llena otro diccionario con la paleta y los estilos del tema actual. Sirve para una ventana que corre en su propio hilo
        /// (los recursos de WPF no se comparten entre hilos). No se actualiza si luego cambia el tema.</summary>
        public static void Llenar(ResourceDictionary r)
        {
            foreach (var kv in Paleta)
            {
                var b = new SolidColorBrush(C(Oscuro ? kv.Value.oscuro : kv.Value.claro));
                b.Freeze();
                r[kv.Key] = b;
            }
            r.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Xaml));
        }

        /// <summary>Barra de título clara u oscura según el tema (para ventanas que no están en Application.Windows).</summary>
        public static void BarraDe(Window w) => BarraTitulo(w);

        public static Color C(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        /// <summary>Fondo, texto y barra de título de una ventana según el tema.</summary>
        public static void Preparar(Window w)
        {
            w.SetResourceReference(Window.BackgroundProperty, "Fondo");
            w.SetResourceReference(Window.ForegroundProperty, "Texto");
            w.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            w.SourceInitialized += (a, b) => BarraTitulo(w);
        }

        public static bool SistemaOscuro()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch { return false; }
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int atributo, ref int valor, int tam);

        static void BarraTitulo(Window w)
        {
            try
            {
                var h = new WindowInteropHelper(w).Handle;
                if (h == IntPtr.Zero) return;
                int v = Oscuro ? 1 : 0;
                DwmSetWindowAttribute(h, 20, ref v, sizeof(int));   // DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 20H1+ y 11)
            }
            catch { }
        }

        // ------------------------------------------------------------------ estilos
        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

  <Style TargetType='{x:Type ToolTip}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ToolTip'>
        <Border Background='{DynamicResource Superficie}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='6' Padding='9,6' Margin='4' MaxWidth='460'>
          <Border.Effect><DropShadowEffect BlurRadius='10' ShadowDepth='2' Opacity='0.18'/></Border.Effect>
          <ContentPresenter><ContentPresenter.Resources><Style TargetType='TextBlock'><Setter Property='TextWrapping' Value='Wrap'/></Style></ContentPresenter.Resources></ContentPresenter>
        </Border>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type Button}'>
    <Setter Property='Background' Value='{DynamicResource Superficie}'/>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='10,4'/>
    <Setter Property='Margin' Value='2'/>
    <Setter Property='MinHeight' Value='28'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='6' Padding='{TemplateBinding Padding}' SnapsToDevicePixels='True'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='False'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource BordeFuerte}'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Presionado}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key='Primario' TargetType='{x:Type Button}' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Background' Value='{DynamicResource Acento}'/>
    <Setter Property='Foreground' Value='{DynamicResource AcentoTexto}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource Acento}'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='6' Padding='{TemplateBinding Padding}' SnapsToDevicePixels='True'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='False'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource AcentoHover}'/><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource AcentoHover}'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.85'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key='Plano' TargetType='{x:Type Button}' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='BorderBrush' Value='Transparent'/>
  </Style>

  <Style TargetType='{x:Type TextBox}'>
    <Setter Property='Background' Value='{DynamicResource Campo}'/>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='CaretBrush' Value='{DynamicResource Texto}'/>
    <Setter Property='SelectionBrush' Value='{DynamicResource Acento}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='6,4'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='TextBox'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5' SnapsToDevicePixels='True'>
          <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource BordeFuerte}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key='BotonCombo' TargetType='{x:Type ToggleButton}'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='ClickMode' Value='Press'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ToggleButton'>
        <Border x:Name='b' Background='{DynamicResource Campo}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='5'>
          <Path HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,9,0' Data='M0,0 L4,4 L8,0' Stroke='{DynamicResource Texto2}' StrokeThickness='1.5'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource BordeFuerte}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type ComboBox}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='MinHeight' Value='28'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='ScrollViewer.CanContentScroll' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ComboBox'>
        <Grid>
          <ToggleButton Style='{StaticResource BotonCombo}' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'/>
          <ContentPresenter IsHitTestVisible='False' Margin='9,3,26,3' VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'
                            Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}'/>
          <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
            <Border Background='{DynamicResource Superficie}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='6' Margin='0,3,6,6' Padding='3'
                    MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
              <Border.Effect><DropShadowEffect BlurRadius='12' ShadowDepth='2' Opacity='0.2'/></Border.Effect>
              <ScrollViewer><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer>
            </Border>
          </Popup>
        </Grid>
        <ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type ComboBoxItem}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='b' Background='Transparent' CornerRadius='4' Padding='8,5'><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
          <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Seleccion}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type CheckBox}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <StackPanel Orientation='Horizontal' Background='Transparent'>
          <Border x:Name='caja' Width='16' Height='16' CornerRadius='4' BorderThickness='1' BorderBrush='{DynamicResource BordeFuerte}' Background='{DynamicResource Campo}' VerticalAlignment='Center'>
            <Path x:Name='v' Data='M3,8 L6.5,11.5 L13,4.5' Stroke='{DynamicResource AcentoTexto}' StrokeThickness='2' Visibility='Collapsed'/>
          </Border>
          <ContentPresenter Margin='7,1,0,1' VerticalAlignment='Center'/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='caja' Property='BorderBrush' Value='{DynamicResource Acento}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='caja' Property='Background' Value='{DynamicResource Acento}'/>
            <Setter TargetName='caja' Property='BorderBrush' Value='{DynamicResource Acento}'/>
            <Setter TargetName='v' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type ListView}'>
    <Setter Property='Background' Value='{DynamicResource Superficie}'/>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
    <Setter Property='BorderThickness' Value='0'/>
  </Style>
  <Style TargetType='{x:Type ListBox}'>
    <Setter Property='Background' Value='{DynamicResource Campo}'/>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='2'/>
  </Style>

  <Style TargetType='{x:Type ListViewItem}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ListViewItem'>
        <Border x:Name='b' Background='Transparent' CornerRadius='5' Padding='0,4' Margin='2,1'>
          <GridViewRowPresenter Content='{TemplateBinding Content}' Columns='{TemplateBinding GridView.ColumnCollection}' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
          <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Seleccion}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type ListBoxItem}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ListBoxItem'>
        <Border x:Name='b' Background='Transparent' CornerRadius='4' Padding='6,3'><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
          <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Seleccion}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type GridViewColumnHeader}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto2}'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='HorizontalContentAlignment' Value='Left'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='GridViewColumnHeader'>
        <Grid Background='{DynamicResource Superficie}'>
          <Border BorderBrush='{DynamicResource Borde}' BorderThickness='0,0,0,1' Padding='8,6,6,6'>
            <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
          </Border>
          <Thumb x:Name='PART_HeaderGripper' HorizontalAlignment='Right' Width='8' Margin='0,0,-4,0' Cursor='SizeWE'>
            <Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='Transparent'><Rectangle Width='1' Margin='0,6' Fill='{DynamicResource Borde}'/></Border></ControlTemplate></Thumb.Template>
          </Thumb>
        </Grid>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type DataGrid}'>
    <Setter Property='Background' Value='{DynamicResource Superficie}'/>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='RowBackground' Value='{DynamicResource Superficie}'/>
    <Setter Property='AlternatingRowBackground' Value='{DynamicResource Superficie2}'/>
    <Setter Property='HorizontalGridLinesBrush' Value='{DynamicResource Borde}'/>
    <Setter Property='VerticalGridLinesBrush' Value='{DynamicResource Borde}'/>
    <Setter Property='RowHeight' Value='26'/>
  </Style>
  <Style TargetType='{x:Type DataGridColumnHeader}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto2}'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='DataGridColumnHeader'>
        <Grid Background='{DynamicResource Superficie}'>
          <Border BorderBrush='{DynamicResource Borde}' BorderThickness='0,0,0,1' Padding='8,7,6,7'>
            <ContentPresenter VerticalAlignment='Center'/>
          </Border>
          <Thumb x:Name='PART_RightHeaderGripper' HorizontalAlignment='Right' Width='8' Margin='0,0,-4,0' Cursor='SizeWE'>
            <Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='Transparent'><Rectangle Width='1' Margin='0,7' Fill='{DynamicResource Borde}'/></Border></ControlTemplate></Thumb.Template>
          </Thumb>
        </Grid>
      </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='{x:Type DataGridCell}'>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='DataGridCell'>
        <Border Background='{TemplateBinding Background}' Padding='6,0'><ContentPresenter VerticalAlignment='Center'/></Border>
      </ControlTemplate></Setter.Value></Setter>
    <Style.Triggers>
      <Trigger Property='IsSelected' Value='True'>
        <Setter Property='Background' Value='{DynamicResource Seleccion}'/>
        <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style TargetType='{x:Type ProgressBar}'>
    <Setter Property='Background' Value='{DynamicResource Borde}'/>
    <Setter Property='Foreground' Value='{DynamicResource Acento}'/>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ProgressBar'>
        <Grid>
          <Border x:Name='PART_Track' Background='{TemplateBinding Background}' CornerRadius='3'/>
          <Border x:Name='PART_Indicator' Background='{TemplateBinding Foreground}' CornerRadius='3' HorizontalAlignment='Left'/>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='{x:Type TabControl}'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='TabControl'>
        <DockPanel>
          <Border DockPanel.Dock='Top' BorderBrush='{DynamicResource Borde}' BorderThickness='0,0,0,1'><TabPanel IsItemsHost='True'/></Border>
          <Border Background='{TemplateBinding Background}' Padding='0,8,0,0'><ContentPresenter ContentSource='SelectedContent'/></Border>
        </DockPanel>
      </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='{x:Type TabItem}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto2}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='TabItem'>
        <Border x:Name='b' BorderThickness='0,0,0,2' BorderBrush='Transparent' Padding='12,7' Margin='0,0,4,-1' Background='Transparent'>
          <ContentPresenter ContentSource='Header'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='{DynamicResource Texto}'/></Trigger>
          <Trigger Property='IsSelected' Value='True'>
            <Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/>
            <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
            <Setter Property='FontWeight' Value='SemiBold'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type Expander}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Expander'>
        <DockPanel>
          <ToggleButton DockPanel.Dock='Top' Cursor='Hand' Content='{TemplateBinding Header}' Foreground='{TemplateBinding Foreground}'
                        IsChecked='{Binding IsExpanded, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
            <ToggleButton.Template>
              <ControlTemplate TargetType='ToggleButton'>
                <Border Background='Transparent' Padding='0,5'>
                  <StackPanel Orientation='Horizontal'>
                    <Path x:Name='a' Data='M0,0 L4,4 L0,8' Stroke='{DynamicResource Texto2}' StrokeThickness='1.5' VerticalAlignment='Center' Margin='2,0,9,0' RenderTransformOrigin='0.5,0.5'/>
                    <ContentPresenter VerticalAlignment='Center'/>
                  </StackPanel>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsChecked' Value='True'><Setter TargetName='a' Property='RenderTransform'><Setter.Value><RotateTransform Angle='90'/></Setter.Value></Setter></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter x:Name='c' Visibility='Collapsed' Margin='16,2,0,0'/>
        </DockPanel>
        <ControlTemplate.Triggers><Trigger Property='IsExpanded' Value='True'><Setter TargetName='c' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style TargetType='{x:Type ContextMenu}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ContextMenu'>
        <Border Background='{DynamicResource Superficie}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='7' Padding='4' Margin='0,0,6,6'>
          <Border.Effect><DropShadowEffect BlurRadius='12' ShadowDepth='2' Opacity='0.22'/></Border.Effect>
          <StackPanel IsItemsHost='True'/>
        </Border>
      </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='{x:Type MenuItem}'>
    <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='MenuItem'>
        <Border x:Name='b' Background='Transparent' CornerRadius='4' Padding='10,6'><ContentPresenter ContentSource='Header'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key='PulgarBarra' TargetType='{x:Type Thumb}'>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Thumb'>
        <Border x:Name='t' Background='{DynamicResource Barra}' CornerRadius='4'/>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='t' Property='Background' Value='{DynamicResource BarraHover}'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='PistaBarra' TargetType='{x:Type RepeatButton}'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='{x:Type ScrollBar}'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Width' Value='11'/>
    <Setter Property='MinWidth' Value='11'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True' Margin='2'>
          <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource PistaBarra}' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
          <Track.Thumb><Thumb Style='{StaticResource PulgarBarra}'/></Track.Thumb>
          <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource PistaBarra}' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
        </Track>
      </ControlTemplate></Setter.Value></Setter>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/>
        <Setter Property='MinWidth' Value='0'/>
        <Setter Property='Height' Value='11'/>
        <Setter Property='MinHeight' Value='11'/>
        <Setter Property='Template'><Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Track x:Name='PART_Track' Margin='2'>
              <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource PistaBarra}' Command='ScrollBar.PageLeftCommand'/></Track.DecreaseRepeatButton>
              <Track.Thumb><Thumb Style='{StaticResource PulgarBarra}'/></Track.Thumb>
              <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource PistaBarra}' Command='ScrollBar.PageRightCommand'/></Track.IncreaseRepeatButton>
            </Track>
          </ControlTemplate></Setter.Value></Setter>
      </Trigger>
    </Style.Triggers>
  </Style>
  <Style TargetType='{x:Type ScrollViewer}'>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ScrollViewer'>
        <Grid>
          <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
          <Grid.RowDefinitions><RowDefinition/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
          <ScrollContentPresenter x:Name='PART_ScrollContentPresenter' CanContentScroll='{TemplateBinding CanContentScroll}' Margin='{TemplateBinding Padding}'/>
          <ScrollBar x:Name='PART_VerticalScrollBar' Grid.Column='1' Maximum='{TemplateBinding ScrollableHeight}' ViewportSize='{TemplateBinding ViewportHeight}'
                     Value='{Binding VerticalOffset, Mode=OneWay, RelativeSource={RelativeSource TemplatedParent}}' Visibility='{TemplateBinding ComputedVerticalScrollBarVisibility}'/>
          <ScrollBar x:Name='PART_HorizontalScrollBar' Grid.Row='1' Orientation='Horizontal' Maximum='{TemplateBinding ScrollableWidth}' ViewportSize='{TemplateBinding ViewportWidth}'
                     Value='{Binding HorizontalOffset, Mode=OneWay, RelativeSource={RelativeSource TemplatedParent}}' Visibility='{TemplateBinding ComputedHorizontalScrollBarVisibility}'/>
        </Grid>
      </ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>";
    }
}
