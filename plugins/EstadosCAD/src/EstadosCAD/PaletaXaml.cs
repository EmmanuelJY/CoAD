using System.Linq;

namespace EstadosCAD
{
    /// <summary>Diseño de la paleta (XAML leído en tiempo de ejecución).</summary>
    public static class PaletaXaml
    {
        // ======================================================= XAML

        const string XamlBase = @"
<ScrollViewer xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
      VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' Background='{DynamicResource Fondo}'>
<Grid Background='{DynamicResource Fondo}' TextElement.Foreground='{DynamicResource Texto}' TextElement.FontSize='12' MinWidth='200'>
  <Grid.Resources>
    <Style TargetType='Button'>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='Background' Value='{DynamicResource Boton}'/>
      <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
      <Setter Property='Padding' Value='7,3'/>
      <Setter Property='Margin' Value='2'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='ClickMode' Value='Press'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                    BorderThickness='1' CornerRadius='3' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/></Trigger>
              <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.7'/></Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key='Estado' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
      <Setter Property='Foreground' Value='White'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Padding' Value='4,7'/>
      <Setter Property='BorderBrush' Value='Transparent'/>
    </Style>
    <Style x:Key='Mini' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
      <Setter Property='Padding' Value='5,1'/>
      <Setter Property='Margin' Value='1'/>
      <Setter Property='FontSize' Value='11'/>
    </Style>
    <Style x:Key='Titulo' TargetType='TextBlock'>
      <Setter Property='Foreground' Value='{DynamicResource TextoSuave}'/>
      <Setter Property='FontSize' Value='11'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Margin' Value='2,8,2,3'/>
    </Style>
    <Style TargetType='CheckBox'><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='ClickMode' Value='Press'/><Setter Property='VerticalAlignment' Value='Center'/></Style>
    <Style TargetType='RadioButton'><Setter Property='Foreground' Value='{DynamicResource Texto}'/><Setter Property='ClickMode' Value='Press'/><Setter Property='Margin' Value='2,2'/></Style>
    <Style TargetType='TreeViewItem'><Setter Property='Foreground' Value='{DynamicResource Texto}'/></Style>
    <Style TargetType='ListBoxItem'>
      <Setter Property='Foreground' Value='{DynamicResource Texto}'/>
      <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ListBoxItem'>
            <Border x:Name='b' Background='Transparent' Padding='5,3' BorderThickness='2,0,0,0' BorderBrush='Transparent'>
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Boton}'/></Trigger>
              <Trigger Property='IsSelected' Value='True'>
                <Setter TargetName='b' Property='Background' Value='{DynamicResource Seleccion}'/>
                <Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Grid.Resources>
  <Grid.RowDefinitions>
    <RowDefinition Height='Auto'/>
    <RowDefinition Height='Auto' MinHeight='70'/>
    <RowDefinition Height='Auto'/>
    <RowDefinition Height='Auto'/>
    <RowDefinition Height='Auto'/>
  </Grid.RowDefinitions>

  <!-- barra de grupos principales -->
  <DockPanel Grid.Row='0' Margin='6,6,6,0' LastChildFill='False'>
    <TextBlock Text='GRUPOS' Style='{StaticResource Titulo}' VerticalAlignment='Center' DockPanel.Dock='Left'/>
    <Button x:Name='btnNuevo' Content='＋ Nuevo' DockPanel.Dock='Right' ToolTip='Crear un grupo principal y activarlo'/>
  </DockPanel>

  <Grid Grid.Row='1' Margin='6,0,6,0'>
    <ListBox x:Name='lstGrupos' Height='150' Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}'
             ScrollViewer.HorizontalScrollBarVisibility='Disabled' ToolTip='Clic: activar · doble clic: renombrar'>
      <ListBox.ItemTemplate>
        <DataTemplate>
          <Grid Opacity='{Binding Opacidad}' ToolTip='{Binding Tip}'>
            <Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
            <Grid.RowDefinitions><RowDefinition/><RowDefinition/></Grid.RowDefinitions>
            <TextBlock Grid.Column='0' TextTrimming='CharacterEllipsis' FontStyle='{Binding Estilo}'>
              <Run Text='{Binding Marca, Mode=OneWay}' Foreground='#4CAF50'/><Run Text='{Binding Nombre, Mode=OneWay}'/>
            </TextBlock>
            <TextBlock Grid.Column='1' Text='{Binding Detalle}' Foreground='{DynamicResource TextoSuave}' Margin='6,0,0,0'/>
            <ProgressBar Grid.Row='1' Grid.ColumnSpan='2' Height='3' Margin='0,2,0,0' Minimum='0' Maximum='100' Value='{Binding Progreso, Mode=OneWay}'
                         Foreground='#4CAF50' Background='{DynamicResource Borde}' BorderThickness='0'/>
          </Grid>
        </DataTemplate>
      </ListBox.ItemTemplate>
    </ListBox>
    <TextBlock x:Name='txtVacio' TextWrapping='Wrap' Margin='12' Foreground='{DynamicResource TextoSuave}' IsHitTestVisible='False'
               Text='No hay grupos en este dibujo. Crea uno con ＋ Nuevo o importa una lista.'/>
  </Grid>

  <StackPanel Grid.Row='2' Margin='6,0,6,0'>
    <CheckBox x:Name='chkCerrados' Content='Ver cerrados' Margin='2,4,0,2'/>
    <UniformGrid Rows='1'>
      <Button x:Name='btnRenombrar' Content='Renombrar' Style='{StaticResource Mini}'/>
      <Button x:Name='btnCerrar' Content='Cerrar' Style='{StaticResource Mini}'/>
      <Button x:Name='btnEliminar' Content='Eliminar' Style='{StaticResource Mini}' ToolTip='Elimina el grupo (los objetos no se borran)'/>
    </UniformGrid>
    <UniformGrid Rows='1'>
      <Button x:Name='btnImportar' Content='Importar…' Style='{StaticResource Mini}' ToolTip='Importar una lista de grupos desde .txt / .csv (ESTIMPORTAR)'/>
      <Button x:Name='btnPegar' Content='Pegar lista' Style='{StaticResource Mini}' ToolTip='Crear grupos con la lista copiada en el portapapeles (p. ej. una columna de Excel)'/>
      <Button x:Name='btnExportar' Content='Exportar…' Style='{StaticResource Mini}' ToolTip='Informe CSV de grupos, estados y elementos (ESTEXPORTAR)'/>
    </UniformGrid>

    <Border Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='3' Padding='7,5' Margin='0,6,0,0'>
      <StackPanel>
        <TextBlock x:Name='txtInfo' TextWrapping='Wrap' FontWeight='SemiBold'/>
        <ProgressBar x:Name='barra' Height='6' Margin='0,5,0,0' Minimum='0' Maximum='100' Foreground='#4CAF50' Background='{DynamicResource Borde}' BorderThickness='0'/>
        <TextBlock x:Name='txtAislado' Text='Hay un aislamiento activo (Fin aislar para volver).' Foreground='#E8A33D' FontSize='11' Margin='0,4,0,0' TextWrapping='Wrap'/>
      </StackPanel>
    </Border>

    <StackPanel x:Name='panelModo'>
      <TextBlock Text='MODO' Style='{StaticResource Titulo}'/>
      <RadioButton x:Name='rbModo3' GroupName='modo'><TextBlock TextWrapping='Wrap' Text='3 estados: To Do · Process · Complete'/></RadioButton>
      <RadioButton x:Name='rbModo2' GroupName='modo'><TextBlock TextWrapping='Wrap' Text='2 estados: To Do · Completed'/></RadioButton>
    </StackPanel>

    <StackPanel x:Name='panelAsignar'>
      <TextBlock Text='CAMBIAR ESTADO' Style='{StaticResource Titulo}' ToolTip='Usa la selección actual o pide designar objetos'/>
      <UniformGrid Rows='1'>
        <Button x:Name='btnToDo' Content='To Do' Style='{StaticResource Estado}' Background='{DynamicResource CToDo}' ToolTip='ESTTODO'/>
        <Button x:Name='btnProceso' Content='Process' Style='{StaticResource Estado}' Background='{DynamicResource CProcess}' ToolTip='ESTPROCESO'/>
        <Button x:Name='btnCompleto' Content='Complete' Style='{StaticResource Estado}' Background='{DynamicResource CComplete}' ToolTip='ESTCOMPLETO'/>
      </UniformGrid>
      <UniformGrid Rows='1'>
        <Button x:Name='btnCiclar' Content='↻ Ciclar' ToolTip='Pasa cada objeto al estado siguiente (ESTCICLAR)'/>
        <Button x:Name='btnQuitar' Content='Quitar' ToolTip='Quita los objetos del grupo activo (ESTQUITAR)'/>
        <Button x:Name='btnInfo' Content='Consultar' ToolTip='En qué grupos y estados está cada objeto (ESTINFO)'/>
      </UniformGrid>
    </StackPanel>

    <StackPanel x:Name='panelEstados'>
      <TextBlock Text='ESTADOS DEL GRUPO' Style='{StaticResource Titulo}'/>
      <Border Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' CornerRadius='3' Padding='4,2'>
        <StackPanel>
          ROWS
        </StackPanel>
      </Border>
    </StackPanel>

    <StackPanel x:Name='panelVista'>
      <TextBlock Text='VISTA' Style='{StaticResource Titulo}'/>
      <UniformGrid Columns='2'>
        <Button x:Name='btnAislarGrupo' Content='Aislar grupo' ToolTip='Oculta todo lo que no pertenece al grupo activo (ESTAISLAR)'/>
        <Button x:Name='btnSelGrupo' Content='Seleccionar' ToolTip='Selecciona todos los elementos del grupo (ESTSEL)'/>
        <Button x:Name='btnFinAislar' Content='Fin aislar' ToolTip='Vuelve a mostrar lo que ocultó el aislamiento (ESTFINAISLAR)'/>
        <Button x:Name='btnMostrarTodo' Content='Mostrar todo' ToolTip='Termina el aislamiento y revela todos los estados ocultos (ESTMOSTRARTODO)'/>
      </UniformGrid>
      <CheckBox x:Name='chkColores' Margin='2,5,2,0' ToolTip='To Do rojo, Process naranja, Complete verde. No modifica los objetos.'><TextBlock TextWrapping='Wrap' Text='Colorear por estado'/></CheckBox>
    </StackPanel>
    <TextBlock Text='ELEMENTOS (doble clic: ir al objeto)' Style='{StaticResource Titulo}'/>
  </StackPanel>

  <TreeView x:Name='arbol' Grid.Row='3' Margin='6,0,6,0' Height='230' Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}'/>

  <TextBlock x:Name='txtSel' Grid.Row='4' Margin='8,5,8,7' TextWrapping='Wrap' FontSize='11' Foreground='{DynamicResource TextoSuave}'/>
</Grid>
</ScrollViewer>";

        const string FilaXaml = @"
          <Grid x:Name='filaK' Margin='0,1'>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/>
              <ColumnDefinition Width='Auto'/><ColumnDefinition Width='Auto'/><ColumnDefinition Width='Auto'/>
            </Grid.ColumnDefinitions>
            <Border Width='10' Height='10' CornerRadius='2' Background='{DynamicResource CK}' Margin='2,0,6,0' VerticalAlignment='Center'/>
            <TextBlock x:Name='nomK' Grid.Column='1' VerticalAlignment='Center'/>
            <TextBlock x:Name='cntK' Grid.Column='2' VerticalAlignment='Center' FontWeight='SemiBold' Margin='4,0,8,0' MinWidth='24' TextAlignment='Right'/>
            <CheckBox x:Name='visK' Grid.Column='3' ToolTip='Visible / oculto (ESTOCULTAR · ESTMOSTRAR)' Margin='0,0,4,0'/>
            <Button x:Name='selK' Grid.Column='4' Content='Sel' Style='{StaticResource Mini}' ToolTip='Seleccionar los elementos de este estado'/>
            <Button x:Name='aisK' Grid.Column='5' Content='Aislar' Style='{StaticResource Mini}' ToolTip='Mostrar solo este estado'/>
          </Grid>";

        public static string Construir() => XamlBase.Replace("ROWS", string.Concat(new[] { "ToDo", "Process", "Complete" }.Select(e => FilaXaml.Replace("K'", e + "'").Replace("CK}", "C" + e + "}"))));
    }
}
