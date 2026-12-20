// Diseño XAML de la ventana independiente de ExportarDatos (WPF, estilo moderno, tema claro/oscuro).
// Sin dependencia de AutoCAD para poder validarlo en tests/Pruebas.
using System;
using System.Windows;
using System.Windows.Media;

namespace ExportarDatos.Interfaz
{
    public static class VentanaXaml
    {
        public static void AplicarRecursos(ResourceDictionary res, bool oscuro)
        {
            void B(string k, string hex) => res[k] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            if (oscuro)
            {
                B("Fondo", "#1E2229");
                B("Barra", "#181B21");
                B("Panel", "#252A33");
                B("FilaAlt", "#2B313C");
                B("Entrada", "#1B1F26");
                B("Boton", "#323946");
                B("BotonHover", "#3D4555");
                B("Texto", "#E8ECF1");
                B("TextoSuave", "#99A3B2");
                B("Borde", "#3A4250");
                B("Acento", "#2D8CEB");
                B("AcentoHover", "#3E9BF5");
                B("AcentoSuave", "#223A54");
                B("Seleccion", "#254C73");
                B("Peligro", "#D9534F");
                B("Aviso", "#E5A53E");
            }
            else
            {
                B("Fondo", "#F3F5F8");
                B("Barra", "#E9EDF2");
                B("Panel", "#FFFFFF");
                B("FilaAlt", "#F8FAFC");
                B("Entrada", "#FFFFFF");
                B("Boton", "#E6EAF0");
                B("BotonHover", "#D9DFE8");
                B("Texto", "#1B2028");
                B("TextoSuave", "#5B6573");
                B("Borde", "#CFD6DF");
                B("Acento", "#1F6FB2");
                B("AcentoHover", "#2880C9");
                B("AcentoSuave", "#DCEBF8");
                B("Seleccion", "#CFE5F7");
                B("Peligro", "#C93B37");
                B("Aviso", "#C07A12");
            }
        }

        public static string Construir() => Xaml;

        const string Xaml = @"
<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
      xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
      Background='{DynamicResource Fondo}'
      TextElement.Foreground='{DynamicResource Texto}'
      TextElement.FontFamily='Segoe UI'
      TextElement.FontSize='12'>

  <Grid.Resources>
    <!-- Botón estándar -->
    <Style TargetType='Button'>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='Background' Value='{DynamicResource Boton}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='Padding' Value='10,5'/>
      <Setter Property='Margin' Value='0,0,6,0'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='VerticalContentAlignment' Value='Center'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                    BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='b' Property='Background' Value='{DynamicResource BotonHover}'/>
                <Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/>
              </Trigger>
              <Trigger Property='IsPressed' Value='True'>
                <Setter TargetName='b' Property='Opacity' Value='0.82'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter Property='Opacity' Value='0.42'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Botón primario -->
    <Style x:Key='Primario' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
      <Setter Property='Background' Value='{DynamicResource Acento}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Acento}'/>
      <Setter Property='Foreground' Value='White'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                    BorderThickness='1' CornerRadius='5' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='b' Property='Background' Value='{DynamicResource AcentoHover}'/>
              </Trigger>
              <Trigger Property='IsPressed' Value='True'>
                <Setter TargetName='b' Property='Opacity' Value='0.85'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter Property='Opacity' Value='0.42'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Botón compacto -->
    <Style x:Key='Mini' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
      <Setter Property='Padding' Value='7,3'/>
      <Setter Property='FontSize' Value='11.5'/>
      <Setter Property='Margin' Value='0,0,4,0'/>
    </Style>

    <!-- Botón de navegación lateral -->
    <Style x:Key='Nav' TargetType='RadioButton'>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='Background' Value='Transparent'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Margin' Value='8,2'/>
      <Setter Property='FontSize' Value='12.5'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='RadioButton'>
            <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='6' Padding='10,8' BorderThickness='3,0,0,0' BorderBrush='Transparent'>
              <ContentPresenter VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='b' Property='Background' Value='{DynamicResource Boton}'/>
              </Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='b' Property='Background' Value='{DynamicResource AcentoSuave}'/>
                <Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/>
                <Setter Property='FontWeight' Value='SemiBold'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Sub-pestaña horizontal (Objetos / Dato / Varios elementos) -->
    <Style x:Key='SubTab' TargetType='RadioButton'>
      <Setter Property='Foreground' Value='{DynamicResource TextoSuave}'/>
      <Setter Property='Background' Value='Transparent'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Margin' Value='0,0,4,0'/>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='RadioButton'>
            <Border x:Name='b' Background='{TemplateBinding Background}' Padding='10,6' BorderThickness='0,0,0,2' BorderBrush='Transparent'>
              <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
              </Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
                <Setter Property='FontWeight' Value='SemiBold'/>
                <Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Entradas -->
    <Style TargetType='TextBox'>
      <Setter Property='Background' Value='{DynamicResource Entrada}'/>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='CaretBrush' Value='{DynamicResource Texto}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='Padding' Value='6,4'/>
      <Setter Property='VerticalContentAlignment' Value='Center'/>
    </Style>

    <Style TargetType='ComboBoxItem'>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='Background' Value='{DynamicResource Entrada}'/>
      <Setter Property='Padding' Value='8,5'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ComboBoxItem'>
            <Border x:Name='b' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsHighlighted' Value='True'>
                <Setter TargetName='b' Property='Background' Value='{DynamicResource Seleccion}'/>
              </Trigger>
              <Trigger Property='IsSelected' Value='True'>
                <Setter TargetName='b' Property='Background' Value='{DynamicResource AcentoSuave}'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType='ComboBox'>
      <Setter Property='Background' Value='{DynamicResource Entrada}'/>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='Padding' Value='8,4'/>
      <Setter Property='MinHeight' Value='28'/>
      <Setter Property='VerticalContentAlignment' Value='Center'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ComboBox'>
            <Grid>
              <ToggleButton x:Name='Toggle' Focusable='False' ClickMode='Press'
                            IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
                <ToggleButton.Template>
                  <ControlTemplate TargetType='ToggleButton'>
                    <Border x:Name='b' Background='{DynamicResource Entrada}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='4'>
                      <DockPanel>
                        <TextBlock DockPanel.Dock='Right' Text='▾' Foreground='{DynamicResource TextoSuave}' VerticalAlignment='Center' Margin='6,0,8,0' FontSize='11'/>
                        <Grid/>
                      </DockPanel>
                    </Border>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </ToggleButton.Template>
              </ToggleButton>
              <ContentPresenter x:Name='ContentSite' IsHitTestVisible='False'
                                Content='{TemplateBinding SelectionBoxItem}'
                                ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                                ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}'
                                Margin='8,3,24,3' VerticalAlignment='Center' HorizontalAlignment='Left'/>
              <TextBox x:Name='PART_EditableTextBox' Visibility='Hidden' IsReadOnly='{TemplateBinding IsReadOnly}'
                       Background='Transparent' Foreground='{DynamicResource Texto}' CaretBrush='{DynamicResource Texto}'
                       BorderThickness='0' Padding='0' Margin='6,2,24,2' VerticalAlignment='Center'/>
              <Popup x:Name='Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Slide'>
                <Border MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'
                        Background='{DynamicResource Entrada}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='4' Margin='0,2,0,0'>
                  <ScrollViewer SnapsToDevicePixels='True' VerticalScrollBarVisibility='Auto'>
                    <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
                  </ScrollViewer>
                </Border>
              </Popup>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property='IsEditable' Value='True'>
                <Setter Property='IsTabStop' Value='False'/>
                <Setter TargetName='PART_EditableTextBox' Property='Visibility' Value='Visible'/>
                <Setter TargetName='ContentSite' Property='Visibility' Value='Hidden'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter Property='Opacity' Value='0.45'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType='CheckBox'>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
      <Setter Property='Margin' Value='0,3'/>
    </Style>

    <Style TargetType='RadioButton'>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
      <Setter Property='Margin' Value='0,2,12,2'/>
    </Style>

    <!-- DataGrid moderno -->
    <Style TargetType='DataGrid'>
      <Setter Property='Background' Value='{DynamicResource Entrada}'/>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='RowBackground' Value='{DynamicResource Entrada}'/>
      <Setter Property='AlternatingRowBackground' Value='{DynamicResource FilaAlt}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='HorizontalGridLinesBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='VerticalGridLinesBrush' Value='Transparent'/>
      <Setter Property='HeadersVisibility' Value='Column'/>
      <Setter Property='GridLinesVisibility' Value='Horizontal'/>
      <Setter Property='CanUserAddRows' Value='False'/>
      <Setter Property='CanUserDeleteRows' Value='False'/>
      <Setter Property='CanUserResizeRows' Value='False'/>
      <Setter Property='RowHeight' Value='26'/>
      <Setter Property='SelectionMode' Value='Single'/>
      <Setter Property='AutoGenerateColumns' Value='False'/>
      <Setter Property='ScrollViewer.VerticalScrollBarVisibility' Value='Auto'/>
      <Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Auto'/>
      <Setter Property='ScrollViewer.CanContentScroll' Value='True'/>
    </Style>

    <Style TargetType='DataGridColumnHeader'>
      <Setter Property='Background' Value='{DynamicResource Panel}'/>
      <Setter Property='Foreground' Value='{DynamicResource TextoSuave}'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='FontSize' Value='11.5'/>
      <Setter Property='Padding' Value='8,5'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='BorderThickness' Value='0,0,0,1'/>
    </Style>

    <Style TargetType='DataGridCell'>
      <Setter Property='BorderThickness' Value='0'/>
      <Setter Property='Padding' Value='8,3'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='DataGridCell'>
            <Border Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
              <ContentPresenter VerticalAlignment='Center'/>
            </Border>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
      <Style.Triggers>
        <Trigger Property='IsSelected' Value='True'>
          <Setter Property='Background' Value='{DynamicResource Seleccion}'/>
          <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
        </Trigger>
      </Style.Triggers>
    </Style>

    <Style TargetType='ListBox'>
      <Setter Property='Background' Value='{DynamicResource Entrada}'/>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='BorderThickness' Value='1'/>
    </Style>

    <Style x:Key='TituloSeccion' TargetType='TextBlock'>
      <Setter Property='FontSize' Value='15'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Margin' Value='0,0,0,8'/>
    </Style>

    <Style x:Key='Etiqueta' TargetType='TextBlock'>
      <Setter Property='Foreground' Value='{DynamicResource TextoSuave}'/>
      <Setter Property='VerticalAlignment' Value='Center'/>
      <Setter Property='Margin' Value='0,0,8,0'/>
    </Style>

    <Style x:Key='Suave' TargetType='TextBlock'>
      <Setter Property='Foreground' Value='{DynamicResource TextoSuave}'/>
      <Setter Property='FontSize' Value='11.5'/>
      <Setter Property='TextWrapping' Value='Wrap'/>
    </Style>

    <Style x:Key='Tarjeta' TargetType='Border'>
      <Setter Property='Background' Value='{DynamicResource Panel}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='CornerRadius' Value='7'/>
      <Setter Property='Padding' Value='12'/>
    </Style>
  </Grid.Resources>

  <Grid.RowDefinitions>
    <RowDefinition Height='Auto'/>
    <RowDefinition Height='*'/>
    <RowDefinition Height='5'/>
    <RowDefinition x:Name='filaPreview' Height='185' MinHeight='90'/>
    <RowDefinition Height='Auto'/>
  </Grid.RowDefinitions>

  <!-- ==================== BARRA SUPERIOR ==================== -->
  <Border Grid.Row='0' Background='{DynamicResource Barra}' BorderBrush='{DynamicResource Borde}' BorderThickness='0,0,0,1' Padding='12,8'>
    <DockPanel LastChildFill='False'>
      <StackPanel Orientation='Horizontal' DockPanel.Dock='Left' VerticalAlignment='Center'>
        <TextBlock Text='Plantilla:' Style='{StaticResource Etiqueta}' FontWeight='SemiBold'/>
        <ComboBox x:Name='cboPlantilla' Width='250' Margin='0,0,8,0' ToolTip='Plantilla activa'/>
        <Button x:Name='btnGuardar' Content='Guardar' ToolTip='Guarda la plantilla (Ctrl+S)'/>
        <Button x:Name='btnNueva' Content='Nueva' ToolTip='Crea una plantilla nueva'/>
        <Button x:Name='btnMenu' Content='☰' Padding='8,5' ToolTip='Duplicar, renombrar, abrir, eliminar, carpeta'/>
        <TextBlock x:Name='lblMod' VerticalAlignment='Center' Margin='6,0,0,0' Foreground='{DynamicResource Aviso}' FontWeight='SemiBold'/>
      </StackPanel>
      <StackPanel Orientation='Horizontal' DockPanel.Dock='Right' VerticalAlignment='Center'>
        <TextBlock Text='Modo:' Style='{StaticResource Etiqueta}'/>
        <RadioButton x:Name='rbLotes' Content='Por lotes' GroupName='Modo' ToolTip='Cada selección + Enter es un lote (una fila)'/>
        <RadioButton x:Name='rbConjunto' Content='Conjunto' GroupName='Modo' Margin='0,2,0,2' ToolTip='Una sola selección; Enter exporta'/>
      </StackPanel>
    </DockPanel>
  </Border>

  <!-- ==================== CUERPO: BARRA LATERAL + CONTENIDO ==================== -->
  <Grid Grid.Row='1'>
    <Grid.ColumnDefinitions>
      <ColumnDefinition Width='158'/>
      <ColumnDefinition Width='*'/>
    </Grid.ColumnDefinitions>

    <!-- Barra lateral -->
    <Border Grid.Column='0' Background='{DynamicResource Barra}' BorderBrush='{DynamicResource Borde}' BorderThickness='0,0,1,0' Padding='0,10,0,10'>
      <DockPanel>
        <StackPanel DockPanel.Dock='Top'>
          <RadioButton x:Name='navPlantilla' Style='{StaticResource Nav}' GroupName='Sec' Content='Plantilla'/>
          <RadioButton x:Name='navColumnas' Style='{StaticResource Nav}' GroupName='Sec' Content='Columnas' IsChecked='True'/>
          <RadioButton x:Name='navSalida' Style='{StaticResource Nav}' GroupName='Sec' Content='Salida'/>
          <RadioButton x:Name='navAcciones' Style='{StaticResource Nav}' GroupName='Sec' Content='Acciones'/>
          <RadioButton x:Name='navLisp' Style='{StaticResource Nav}' GroupName='Sec' Content='LISP'/>
        </StackPanel>
        <Border DockPanel.Dock='Bottom' Margin='10,8,10,0' Padding='8' Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='6'>
          <StackPanel>
            <TextBlock Text='Resumen' FontWeight='SemiBold' FontSize='11' Foreground='{DynamicResource TextoSuave}' Margin='0,0,0,4'/>
            <TextBlock x:Name='lblEstado' Style='{StaticResource Suave}' FontSize='11'/>
          </StackPanel>
        </Border>
        <Grid/>
      </DockPanel>
    </Border>

    <!-- Área de contenido -->
    <Grid Grid.Column='1' Margin='12,10,12,8'>

      <!-- ========== SECCIÓN 1: PLANTILLA ========== -->
      <ScrollViewer x:Name='secPlantilla' Visibility='Collapsed' VerticalScrollBarVisibility='Auto'>
        <StackPanel MaxWidth='720' HorizontalAlignment='Left'>
          <TextBlock Text='Plantilla' Style='{StaticResource TituloSeccion}'/>
          <Border Style='{StaticResource Tarjeta}' Margin='0,0,0,10'>
            <StackPanel>
              <TextBlock Text='Descripción' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
              <TextBox x:Name='txtDesc' TextWrapping='Wrap' AcceptsReturn='True' Height='64' VerticalContentAlignment='Top'/>
              <TextBlock x:Name='lblModo' Style='{StaticResource Suave}' Margin='0,10,0,0'/>
            </StackPanel>
          </Border>
          <Border Style='{StaticResource Tarjeta}'>
            <StackPanel>
              <TextBlock Text='Gestión' FontWeight='SemiBold' Margin='0,0,0,8'/>
              <WrapPanel>
                <Button x:Name='btnPlDuplicar' Content='Duplicar' Margin='0,0,6,6'/>
                <Button x:Name='btnPlRenombrar' Content='Renombrar…' Margin='0,0,6,6'/>
                <Button x:Name='btnPlGuardarComo' Content='Guardar como…' Margin='0,0,6,6'/>
                <Button x:Name='btnPlAbrir' Content='Abrir…' Margin='0,0,6,6'/>
                <Button x:Name='btnPlEliminar' Content='Eliminar' Margin='0,0,6,6'/>
                <Button x:Name='btnPlCarpeta' Content='Carpeta' Margin='0,0,6,6' ToolTip='Abrir carpeta de plantillas'/>
                <Button x:Name='btnPlEjemplos' Content='Restaurar ejemplos' Margin='0,0,6,6'/>
              </WrapPanel>
            </StackPanel>
          </Border>
        </StackPanel>
      </ScrollViewer>

      <!-- ========== SECCIÓN 2: COLUMNAS (Lista arriba + Detalle abajo) ========== -->
      <Grid x:Name='secColumnas' Visibility='Visible'>
        <Grid.RowDefinitions>
          <RowDefinition Height='1.05*' MinHeight='140'/>
          <RowDefinition Height='8'/>
          <RowDefinition Height='1.1*' MinHeight='165'/>
        </Grid.RowDefinitions>

        <!-- Arriba: lista de columnas -->
        <Border Grid.Row='0' Style='{StaticResource Tarjeta}' Padding='10'>
          <DockPanel>
            <DockPanel DockPanel.Dock='Top' LastChildFill='False' Margin='0,0,0,8'>
              <TextBlock Text='Columnas' FontWeight='SemiBold' FontSize='13.5' VerticalAlignment='Center' DockPanel.Dock='Left' Margin='0,0,12,0'/>
              <WrapPanel DockPanel.Dock='Right' VerticalAlignment='Center'>
                <Button x:Name='btnColObjeto' Content='+ Desde objeto…' Style='{StaticResource Primario}' Padding='9,4' FontSize='11.5' ToolTip='Designe un objeto y elija el dato'/>
                <Button x:Name='btnColVacia' Content='+ Vacía' Style='{StaticResource Mini}'/>
                <Button x:Name='btnColDup' Content='Duplicar' Style='{StaticResource Mini}'/>
                <Button x:Name='btnColQuitar' Content='Quitar' Style='{StaticResource Mini}'/>
                <Button x:Name='btnColSubir' Content='▲' Style='{StaticResource Mini}' ToolTip='Subir'/>
                <Button x:Name='btnColBajar' Content='▼' Style='{StaticResource Mini}' Margin='0' ToolTip='Bajar'/>
              </WrapPanel>
            </DockPanel>
            <DataGrid x:Name='gCols'>
              <DataGrid.Columns>
                <DataGridCheckBoxColumn Header='Guía' Binding='{Binding Guia, UpdateSourceTrigger=PropertyChanged}' Width='52'/>
                <DataGridTextColumn Header='Nombre' Binding='{Binding Nombre, UpdateSourceTrigger=PropertyChanged}' Width='135'/>
                <DataGridTextColumn Header='Dato' Binding='{Binding Propiedad}' IsReadOnly='True' Width='120'/>
                <DataGridTextColumn Header='Proceso' Binding='{Binding ProcesoTexto}' IsReadOnly='True' Width='115'/>
                <DataGridCheckBoxColumn Header='Desp.' Binding='{Binding Desplegar, UpdateSourceTrigger=PropertyChanged}' Width='56'/>
                <DataGridCheckBoxColumn Header='Ver' Binding='{Binding Visible, UpdateSourceTrigger=PropertyChanged}' Width='46'/>
                <DataGridTextColumn Header='Objetos (filtro)' Binding='{Binding FiltroResumen}' IsReadOnly='True' Width='*' MinWidth='180'/>
              </DataGrid.Columns>
            </DataGrid>
          </DockPanel>
        </Border>

        <GridSplitter Grid.Row='1' HorizontalAlignment='Stretch' VerticalAlignment='Stretch' Background='Transparent'/>

        <!-- Abajo: detalle de la columna seleccionada -->
        <Border Grid.Row='2' x:Name='panelDetalle' Style='{StaticResource Tarjeta}' Padding='10'>
          <DockPanel>
            <DockPanel DockPanel.Dock='Top' LastChildFill='False' Margin='0,0,0,8'>
              <TextBlock x:Name='lblColSel' Text='Columna' FontWeight='SemiBold' FontSize='13.5' VerticalAlignment='Center' DockPanel.Dock='Left' Margin='0,0,18,0'/>
              <Border DockPanel.Dock='Left' BorderBrush='{DynamicResource Borde}' BorderThickness='0,0,0,1'>
                <StackPanel Orientation='Horizontal'>
                  <RadioButton x:Name='subObjetos' Style='{StaticResource SubTab}' GroupName='SubCol' Content='Objetos' IsChecked='True'/>
                  <RadioButton x:Name='subDato' Style='{StaticResource SubTab}' GroupName='SubCol' Content='Dato'/>
                  <RadioButton x:Name='subVarios' Style='{StaticResource SubTab}' GroupName='SubCol' Content='Varios elementos'/>
                </StackPanel>
              </Border>
            </DockPanel>

            <!-- Sub-pestaña Objetos (reglas) -->
            <DockPanel x:Name='pagObjetos' Visibility='Visible'>
              <DockPanel DockPanel.Dock='Top' LastChildFill='False' Margin='0,0,0,6'>
                <WrapPanel DockPanel.Dock='Left' VerticalAlignment='Center'>
                  <Button x:Name='btnReglaMas' Content='+ Regla' Style='{StaticResource Mini}'/>
                  <Button x:Name='btnReglaObj' Content='Desde objeto…' Style='{StaticResource Mini}' ToolTip='Crear reglas con los valores de un objeto'/>
                  <Button x:Name='btnReglaQuitar' Content='Quitar' Style='{StaticResource Mini}'/>
                </WrapPanel>
                <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center'>
                  <RadioButton x:Name='rbTodas' Content='Cumplir todas (Y)' GroupName='ReglaLogica' Margin='12,2,14,2'/>
                  <RadioButton x:Name='rbAlguna' Content='Cumplir alguna (O)' GroupName='ReglaLogica' Margin='0,2'/>
                </StackPanel>
              </DockPanel>
              <TextBlock DockPanel.Dock='Bottom' Style='{StaticResource Suave}' Margin='0,6,0,0'
                         Text='Sin reglas activas la columna toma todos los objetos del lote. Clic derecho en Propiedad: lista.'/>
              <DataGrid x:Name='gReglas'>
                <DataGrid.Columns>
                  <DataGridCheckBoxColumn Header='Usar' Binding='{Binding Usar, UpdateSourceTrigger=PropertyChanged}' Width='52'/>
                  <DataGridTextColumn Header='Propiedad' Binding='{Binding Propiedad, UpdateSourceTrigger=PropertyChanged}' Width='145'/>
                  <DataGridComboBoxColumn Header='Operador' SelectedItemBinding='{Binding Operador, UpdateSourceTrigger=PropertyChanged}' Width='115'/>
                  <DataGridTextColumn Header='Valor' Binding='{Binding Valor, UpdateSourceTrigger=PropertyChanged}' Width='*' MinWidth='160'/>
                </DataGrid.Columns>
              </DataGrid>
            </DockPanel>

            <!-- Sub-pestaña Dato -->
            <ScrollViewer x:Name='pagDato' Visibility='Collapsed' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Auto'>
              <StackPanel>
                <TextBlock Text='Propiedad' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                <DockPanel Margin='0,0,0,4'>
                  <Button x:Name='btnLeerObj' Content='Leer de objeto…' DockPanel.Dock='Right' Style='{StaticResource Mini}' Margin='4,0,0,0'/>
                  <Button x:Name='btnMenuProp' Content='▾' DockPanel.Dock='Right' Style='{StaticResource Mini}' Margin='4,0,0,0' ToolTip='Lista de propiedades por grupo'/>
                  <ComboBox x:Name='cboProp' IsEditable='True'/>
                </DockPanel>
                <TextBlock x:Name='lblAyudaProp' Style='{StaticResource Suave}' Margin='0,2,0,10'/>

                <Grid Margin='0,0,0,8'>
                  <Grid.ColumnDefinitions>
                    <ColumnDefinition Width='*'/>
                    <ColumnDefinition Width='10'/>
                    <ColumnDefinition Width='*'/>
                  </Grid.ColumnDefinitions>
                  <StackPanel Grid.Column='0'>
                    <TextBlock Text='Factor' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                    <TextBox x:Name='txtFactor' ToolTip='Multiplica valores numéricos (ej. 0.001 para mm → m)'/>
                  </StackPanel>
                  <StackPanel Grid.Column='2'>
                    <TextBlock Text='Decimales (-1 = auto)' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                    <TextBox x:Name='txtDecimales' ToolTip='-1 = automático (hasta 4 decimales)'/>
                  </StackPanel>
                </Grid>

                <Grid>
                  <Grid.ColumnDefinitions>
                    <ColumnDefinition Width='*'/>
                    <ColumnDefinition Width='10'/>
                    <ColumnDefinition Width='*'/>
                  </Grid.ColumnDefinitions>
                  <StackPanel Grid.Column='0'>
                    <TextBlock Text='Prefijo' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                    <TextBox x:Name='txtPrefijo'/>
                  </StackPanel>
                  <StackPanel Grid.Column='2'>
                    <TextBlock Text='Sufijo' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                    <TextBox x:Name='txtSufijo'/>
                  </StackPanel>
                </Grid>
              </StackPanel>
            </ScrollViewer>

            <!-- Sub-pestaña Varios elementos -->
            <ScrollViewer x:Name='pagVarios' Visibility='Collapsed' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Auto'>
              <StackPanel>
                <Grid Margin='0,0,0,4'>
                  <Grid.ColumnDefinitions>
                    <ColumnDefinition Width='2*'/>
                    <ColumnDefinition Width='10'/>
                    <ColumnDefinition Width='*'/>
                  </Grid.ColumnDefinitions>
                  <StackPanel Grid.Column='0'>
                    <TextBlock Text='Escribir' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                    <ComboBox x:Name='cboProceso'/>
                  </StackPanel>
                  <StackPanel Grid.Column='2'>
                    <TextBlock Text='Separador' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                    <TextBox x:Name='txtSep' ToolTip='Separador para Lista y Únicos'/>
                  </StackPanel>
                </Grid>
                <TextBlock x:Name='lblAyudaProceso' Style='{StaticResource Suave}' Margin='0,2,0,10'/>

                <TextBlock Text='Ordenar por' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                <ComboBox x:Name='cboOrden' Margin='0,0,0,10'/>

                <CheckBox x:Name='chkDesplegar' Content='Desplegar (cada elemento en una fila debajo)'/>
                <CheckBox x:Name='chkGuia' Content='Columna guía (va primero e identifica la fila)'/>
                <CheckBox x:Name='chkPorElemento' Content='Una fila por elemento guía'/>

                <StackPanel Orientation='Horizontal' Margin='0,6,0,8'>
                  <TextBlock Text='Asociar:' Style='{StaticResource Etiqueta}'/>
                  <ComboBox x:Name='cboAsoc' Width='180'/>
                </StackPanel>

                <TextBlock Style='{StaticResource Suave}'
                           Text='Ejemplo: en Conjunto, guía = polilíneas cerradas con «Una fila por elemento guía» y «Dentro del contorno», y otra columna con textos.'/>
              </StackPanel>
            </ScrollViewer>
          </DockPanel>
        </Border>
      </Grid>

      <!-- ========== SECCIÓN 3: SALIDA ========== -->
      <ScrollViewer x:Name='secSalida' Visibility='Collapsed' VerticalScrollBarVisibility='Auto'>
        <StackPanel MaxWidth='760' HorizontalAlignment='Left'>
          <TextBlock Text='Salida' Style='{StaticResource TituloSeccion}'/>
          <Border Style='{StaticResource Tarjeta}' Margin='0,0,0,10'>
            <StackPanel>
              <Grid Margin='0,0,0,10'>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='160'/>
                  <ColumnDefinition Width='12'/>
                  <ColumnDefinition Width='110'/>
                  <ColumnDefinition Width='12'/>
                  <ColumnDefinition Width='120'/>
                </Grid.ColumnDefinitions>
                <StackPanel Grid.Column='0'>
                  <TextBlock Text='Formato' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                  <ComboBox x:Name='cboFormato'/>
                </StackPanel>
                <StackPanel Grid.Column='2'>
                  <TextBlock Text='Separador' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                  <ComboBox x:Name='cboSepSalida' IsEditable='True'/>
                </StackPanel>
                <StackPanel Grid.Column='4'>
                  <TextBlock Text='Altura (Tabla)' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
                  <TextBox x:Name='txtAltura'/>
                </StackPanel>
              </Grid>

              <TextBlock Text='Archivo' Style='{StaticResource Etiqueta}' Margin='0,0,0,4'/>
              <DockPanel>
                <Button x:Name='btnRuta' Content='…' DockPanel.Dock='Right' Margin='6,0,0,0' Padding='10,4' ToolTip='Elegir carpeta y nombre'/>
                <TextBox x:Name='txtRuta' ToolTip='Variables: {DWGDIR} {DWG} {PLANTILLA} {FECHA} {HORA}'/>
              </DockPanel>
              <TextBlock Text='Variables: {DWGDIR}  {DWG}  {PLANTILLA}  {FECHA}  {HORA}' Style='{StaticResource Suave}' Margin='0,4,0,0'/>
            </StackPanel>
          </Border>

          <Border Style='{StaticResource Tarjeta}'>
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width='*'/>
                <ColumnDefinition Width='16'/>
                <ColumnDefinition Width='*'/>
              </Grid.ColumnDefinitions>
              <StackPanel Grid.Column='0'>
                <CheckBox x:Name='chkVista' Content='Vista previa'/>
                <CheckBox x:Name='chkEncab' Content='Encabezados'/>
                <CheckBox x:Name='chkLote' Content='Columna Lote'/>
                <CheckBox x:Name='chkComa' Content='Coma decimal (12,50)'/>
                <CheckBox x:Name='chkOrdenGuia' Content='Ordenar por guía'/>
              </StackPanel>
              <StackPanel Grid.Column='2'>
                <CheckBox x:Name='chkAgregar' Content='Agregar si existe (CSV/TXT)'/>
                <CheckBox x:Name='chkAbrir' Content='Abrir al terminar'/>
                <CheckBox x:Name='chkResaltar' Content='Resaltar lotes'/>
                <CheckBox x:Name='chkSeleccion' Content='Dejar selección'/>
              </StackPanel>
            </Grid>
          </Border>
        </StackPanel>
      </ScrollViewer>

      <!-- ========== SECCIÓN 4: ACCIONES ========== -->
      <Border x:Name='secAcciones' Visibility='Collapsed' Style='{StaticResource Tarjeta}' Padding='10'>
        <DockPanel>
          <DockPanel DockPanel.Dock='Top' LastChildFill='False' Margin='0,0,0,8'>
            <StackPanel Orientation='Horizontal' DockPanel.Dock='Left' VerticalAlignment='Center'>
              <TextBlock Text='Acciones' FontWeight='SemiBold' FontSize='14' VerticalAlignment='Center' Margin='0,0,18,0'/>
              <CheckBox x:Name='chkAplicarAcc' Content='Aplicar acciones' Margin='0,2,16,2'/>
            </StackPanel>
            <StackPanel Orientation='Horizontal' DockPanel.Dock='Right' VerticalAlignment='Center'>
              <Button x:Name='btnAccMas' Content='+ Acción' Style='{StaticResource Primario}' Padding='9,4' FontSize='11.5'/>
              <Button x:Name='btnAccQuitar' Content='Quitar' Style='{StaticResource Mini}'/>
              <Button x:Name='btnAccSubir' Content='▲' Style='{StaticResource Mini}'/>
              <Button x:Name='btnAccBajar' Content='▼' Style='{StaticResource Mini}' Margin='0'/>
            </StackPanel>
          </DockPanel>
          <TextBlock x:Name='lblAyudaAcc' DockPanel.Dock='Bottom' Style='{StaticResource Suave}' Margin='0,8,0,0' MinHeight='32'/>
          <DataGrid x:Name='gAcc'>
            <DataGrid.Columns>
              <DataGridCheckBoxColumn Header='Usar' Binding='{Binding Usar, UpdateSourceTrigger=PropertyChanged}' Width='52'/>
              <DataGridComboBoxColumn Header='Acción' SelectedItemBinding='{Binding Tipo, UpdateSourceTrigger=PropertyChanged}' Width='125'/>
              <DataGridComboBoxColumn Header='Objetos de' SelectedItemBinding='{Binding ColumnaTexto, UpdateSourceTrigger=PropertyChanged}' Width='120'/>
              <DataGridTextColumn Header='Parámetro' Binding='{Binding Parametro, UpdateSourceTrigger=PropertyChanged}' Width='*' MinWidth='180'/>
              <DataGridTextColumn Header='DX' Binding='{Binding DXTexto, UpdateSourceTrigger=PropertyChanged}' Width='54'/>
              <DataGridTextColumn Header='DY' Binding='{Binding DYTexto, UpdateSourceTrigger=PropertyChanged}' Width='54'/>
              <DataGridTextColumn Header='Altura' Binding='{Binding AlturaTexto, UpdateSourceTrigger=PropertyChanged}' Width='62'/>
              <DataGridTextColumn Header='Resultado en columna' Binding='{Binding ColumnaResultado, UpdateSourceTrigger=PropertyChanged}' Width='150'/>
            </DataGrid.Columns>
          </DataGrid>
        </DockPanel>
      </Border>

      <!-- ========== SECCIÓN 5: LISP ========== -->
      <Border x:Name='secLisp' Visibility='Collapsed' Style='{StaticResource Tarjeta}' Padding='10'>
        <DockPanel>
          <DockPanel DockPanel.Dock='Top' LastChildFill='False' Margin='0,0,0,8'>
            <TextBlock Text='LISP' FontWeight='SemiBold' FontSize='14' VerticalAlignment='Center' DockPanel.Dock='Left' Margin='0,0,16,0'/>
            <WrapPanel DockPanel.Dock='Right' VerticalAlignment='Center'>
              <Button x:Name='btnLispAgregar' Content='Agregar…' Style='{StaticResource Primario}' Padding='9,4' FontSize='11.5'/>
              <Button x:Name='btnLispQuitar' Content='Quitar' Style='{StaticResource Mini}'/>
              <Button x:Name='btnLispCargar' Content='Cargar ahora' Style='{StaticResource Mini}' ToolTip='EXDCARGARLISP'/>
              <Button x:Name='btnLispEjemplos' Content='Ejemplos' Style='{StaticResource Mini}'/>
              <Button x:Name='btnLispGuia' Content='Guía' Style='{StaticResource Mini}' Margin='0'/>
            </WrapPanel>
          </DockPanel>
          <TextBlock DockPanel.Dock='Bottom' Style='{StaticResource Suave}' Margin='0,8,0,0'
                     Text='Función de transformación: en Acciones elija tipo LISP y su nombre como parámetro. Debe registrarse con (vl-acad-defun). LISP maestro: (exd-plantilla) (exd-exportar) (exd-iniciar) (exd-agregar) (exd-terminar) (exd-valores).'/>
          <ListBox x:Name='lstLisp' Padding='4'/>
        </DockPanel>
      </Border>
    </Grid>
  </Grid>

  <!-- ==================== DIVISOR VISTA PREVIA ==================== -->
  <GridSplitter Grid.Row='2' HorizontalAlignment='Stretch' VerticalAlignment='Stretch' Background='{DynamicResource Borde}'/>

  <!-- ==================== VISTA PREVIA EN VIVO ==================== -->
  <Border Grid.Row='3' Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}' BorderThickness='0,1,0,0' Padding='12,6,12,6'>
    <DockPanel>
      <DockPanel DockPanel.Dock='Top' Margin='0,0,0,5'>
        <StackPanel Orientation='Horizontal' DockPanel.Dock='Right' Margin='14,0,0,0'>
          <Button x:Name='btnPrevActualizar' Content='Leer dibujo' Style='{StaticResource Mini}' ToolTip='Lee la selección actual (o el espacio actual) para previsualizar en vivo'/>
          <Button x:Name='btnPrevCopiar' Content='Copiar' Style='{StaticResource Mini}' ToolTip='Copia la vista previa al portapapeles'/>
          <Button x:Name='btnPrevLimpiar' Content='Limpiar' Style='{StaticResource Mini}' Margin='0' ToolTip='Vuelve a la vista de estructura'/>
        </StackPanel>
        <DockPanel VerticalAlignment='Center'>
          <TextBlock DockPanel.Dock='Left' Text='Vista previa' FontWeight='SemiBold' Margin='0,0,12,0' VerticalAlignment='Center'/>
          <TextBlock x:Name='lblPreviewInfo' Style='{StaticResource Suave}' VerticalAlignment='Center' TextWrapping='NoWrap' TextTrimming='CharacterEllipsis'/>
        </DockPanel>
      </DockPanel>
      <DataGrid x:Name='gPreview' IsReadOnly='True' AutoGenerateColumns='True' CanUserSortColumns='False' SelectionUnit='CellOrRowHeader'/>
    </DockPanel>
  </Border>

  <!-- ==================== BARRA INFERIOR ==================== -->
  <Border Grid.Row='4' Background='{DynamicResource Barra}' BorderBrush='{DynamicResource Borde}' BorderThickness='0,1,0,0' Padding='12,8'>
    <DockPanel>
      <StackPanel Orientation='Horizontal' DockPanel.Dock='Left'>
        <Button x:Name='btnExportar' Content='▶ Exportar por lotes' Style='{StaticResource Primario}' Padding='14,6'/>
        <Button x:Name='btnProbar' Content='Probar' ToolTip='EXDPROBAR: muestra la tabla sin guardar ni modificar nada'/>
        <Button x:Name='btnUltimo' Content='Último' ToolTip='EXDULTIMO: ver, copiar o guardar el último resultado'/>
        <Button x:Name='btnDiag' Content='Diagnóstico' ToolTip='EXDDIAG: cuántos objetos cumplen cada filtro'/>
        <Button x:Name='btnAyuda' Content='?' Padding='9,5' ToolTip='EXDAYUDA'/>
      </StackPanel>
      <TextBlock x:Name='lblPaso' DockPanel.Dock='Right' VerticalAlignment='Center' TextAlignment='Right'
                 Foreground='{DynamicResource Acento}' FontWeight='SemiBold' Margin='12,0,0,0' TextTrimming='CharacterEllipsis'/>
    </DockPanel>
  </Border>
</Grid>
";
    }
}
