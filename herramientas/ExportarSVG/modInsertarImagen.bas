Attribute VB_Name = "modInsertarImagen"
'===============================================================================
' Módulo  : modInsertarImagen  (v4; antes modInsertarSVG)
' Objetivo: Insertar rápidamente imágenes en la celda activa: SVG (vectorial)
'           y los formatos usuales (PNG, JPG, GIF, BMP, TIF, EMF, WMF, ICO,
'           WEBP), desde un formulario no modal o directamente desde AutoCAD.
'             - Carpeta que se puede buscar (Examinar...) o pegar su ruta
'               (también acepta la ruta de una imagen: abre su carpeta y la marca).
'             - Lista de imágenes con buscador (varias palabras) y subcarpetas.
'             - Doble clic o Enter sobre un archivo = insertar en la celda activa.
'             - Vista previa: JPG/GIF/BMP/EMF/WMF/ICO se cargan directo (rápido);
'               SVG/PNG/TIF/WEBP pasan por un gráfico oculto exportado a JPG.
'             - Tamaño: ajustar a la celda (o celdas combinadas), alto fijo,
'               ancho fijo (cm), tamaño original, o tamaño original reducido
'               si pasa el margen derecho de impresión; con margen en puntos.
'             - Opciones: bajar a la celda siguiente al insertar, reemplazar la
'               imagen que ya está en la celda e insertar filas para que la
'               imagen tenga su propio espacio (desplaza lo de abajo).
'           Se inserta con Shapes.AddPicture: un SVG sigue siendo vectorial.
'
' Macros públicas (Alt+F8):
'   InstalarFormularioImagen  -> crea o actualiza el formulario frmInsertarImagen
'   InsertarImagen            -> abre el formulario
'
' Recepción desde AutoCAD (ExportarImagen.lsp, Excel = Macro):
'   AutoCAD llama a RecibirImagen(ruta, anchoPx, altoPx, dwg) con
'   Application.Run cada vez que crea una imagen.
'   - NO hace falta abrir el formulario: si está cerrado, la imagen se inserta
'     al instante en la celda activa con la última configuración guardada
'     (tamaño, medida, margen, bajar, reemplazar, insertar filas).
'   - Si el formulario está abierto, usa lo que tenga marcado en ese momento
'     y agrega el archivo a la lista sin regenerar la vista previa.
'   - La casilla "Recibir capturas de AutoCAD" (guardada) activa o desactiva
'     la recepción, esté o no abierto el formulario.
'   - Devuelve a AutoCAD el texto de estado (confirmación).
'   - Nombre de la macro en AutoCAD:
'       RecibirImagen                   si este módulo está en el libro activo
'       PERSONAL.XLSB!RecibirImagen     si está en el libro de macros personal
'       'Libro.xlsm'!RecibirImagen      si está en otro libro abierto
'   Tras actualizar este módulo, ejecute InstalarFormularioImagen una vez.
'
' Requisitos: Excel 365 / 2019 o superior para Windows (inserción de SVG).
'   Para InstalarFormularioImagen hay que activar una sola vez:
'   Archivo > Opciones > Centro de confianza > Configuración del Centro de
'   confianza > Configuración de macros > "Confiar en el acceso al modelo de
'   objetos de proyectos de VBA". Después de crear el formulario se puede
'   volver a desactivar.
' Nota: las macros no se pueden deshacer con Ctrl+Z.
' v4: nombres nuevos (modInsertarImagen, frmInsertarImagen, InsertarImagen,
'     InstalarFormularioImagen, RecibirImagen). Quite del libro el módulo
'     antiguo modInsertarSVG y el formulario frmInsertarSVG. La configuración
'     guardada se conserva. Vista previa con caché en disco y carga diferida;
'     navegación con flechas y RePág/AvPág; la rueda desplaza la lista.
'===============================================================================
Option Explicit

Private Const APP_REG As String = "MacroInsertarSVG"
Private Const SEC_REG As String = "Config"
Private Const TITULO As String = "Insertar imagen"
Private Const FORM_NAME As String = "frmInsertarImagen"
Private Const PT_CM As Double = 28.3464567     ' puntos por centímetro
Private Const MSO_GRAPHIC As Long = 28          ' Shape.Type de un SVG insertado
' Formatos que se listan e insertan (los que Excel acepta en AddPicture)
Private Const EXT_IMG As String = " svg png jpg jpeg jpe jfif gif bmp dib tif tiff emf wmf ico webp "
' Formatos que el control Image carga directo (vista previa rápida)
Private Const EXT_DIRECTA As String = " jpg jpeg jpe jfif gif bmp dib emf wmf ico "

' Opciones de inserción (del formulario o de la configuración guardada)
Private Type OpcIns
    Modo As Long          ' 0 ajustar, 1 alto fijo, 2 ancho fijo, 3 original, 4 original reducido
    Medida As Double      ' cm (modos 1 y 2)
    Margen As Double      ' pt
    Bajar As Boolean
    Reemplazar As Boolean
    Filas As Boolean
End Type

' Estado compartido con el formulario
Private mNom() As String          ' nombre mostrado (relativo a la carpeta)
Private mRuta() As String         ' ruta completa
Private mTotal As Long
Private mCarpeta As String        ' carpeta cargada
Private mCargando As Boolean      ' evita eventos en cascada
Private mWbTmp As Workbook        ' libro oculto para generar las vistas previas
Private mCache As Object          ' ruta SVG -> "jpg|anchoPt|altoPt"
Private mSeqTmp As Long
Private mCo As ChartObject        ' gráfico reutilizable para las vistas previas
Private mSinPreview As Boolean    ' evita generar vistas previas intermedias
Private mMostrada As String       ' ruta cuya vista previa se ve ahora
Private mProgramado As Boolean    ' hay un trabajo diferido pendiente (OnTime)
Private mPrecarga As Long         ' vecinos ya revisados para precargar
Private mUltIdx As Long           ' último elemento mostrado (sentido de avance)
Private mDir As Long              ' +1 bajando, -1 subiendo
Private mRueda As Long            ' giro acumulado (touchpads envían fracciones)
Private Const FILAS_RUEDA As Long = 3     ' filas que desplaza cada muesca de la rueda
Private mFrmRueda As Object
Private mCacheLimpia As Boolean
Private Const MAX_DIRECTA As Long = 1500000   ' JPG/GIF/BMP más grandes van a la caché reducida
Private Const DIAS_CACHE As Long = 30

' Rueda del ratón (gancho de bajo nivel activo solo con el puntero sobre el formulario)
Private Type RECT_API
    Left As Long
    Top As Long
    Right As Long
    Bottom As Long
End Type
Private Const WH_MOUSE_LL As Long = 14
Private Const WM_MOUSEWHEEL As Long = &H20A
#If VBA7 Then
Private Declare PtrSafe Function SetWindowsHookEx Lib "user32" Alias "SetWindowsHookExA" _
    (ByVal idHook As Long, ByVal lpfn As LongPtr, ByVal hmod As LongPtr, ByVal dwThreadId As Long) As LongPtr
Private Declare PtrSafe Function CallNextHookEx Lib "user32" _
    (ByVal hHook As LongPtr, ByVal nCode As Long, ByVal wParam As LongPtr, ByVal lParam As LongPtr) As LongPtr
Private Declare PtrSafe Function UnhookWindowsHookEx Lib "user32" (ByVal hHook As LongPtr) As Long
Private Declare PtrSafe Sub CopyMemory Lib "kernel32" Alias "RtlMoveMemory" _
    (Destination As Any, ByVal Source As LongPtr, ByVal Length As LongPtr)
Private Declare PtrSafe Function GetModuleHandle Lib "kernel32" Alias "GetModuleHandleA" _
    (ByVal lpModuleName As String) As LongPtr
Private Declare PtrSafe Function FindWindow Lib "user32" Alias "FindWindowA" _
    (ByVal lpClassName As String, ByVal lpWindowName As String) As LongPtr
Private Declare PtrSafe Function GetWindowRect Lib "user32" (ByVal hwnd As LongPtr, lpRect As RECT_API) As Long
Private Declare PtrSafe Function GetAsyncKeyState Lib "user32" (ByVal vKey As Long) As Integer
Private mHook As LongPtr
Private mHwndForm As LongPtr
#Else
Private Declare Function SetWindowsHookEx Lib "user32" Alias "SetWindowsHookExA" _
    (ByVal idHook As Long, ByVal lpfn As Long, ByVal hmod As Long, ByVal dwThreadId As Long) As Long
Private Declare Function CallNextHookEx Lib "user32" _
    (ByVal hHook As Long, ByVal nCode As Long, ByVal wParam As Long, ByVal lParam As Long) As Long
Private Declare Function UnhookWindowsHookEx Lib "user32" (ByVal hHook As Long) As Long
Private Declare Sub CopyMemory Lib "kernel32" Alias "RtlMoveMemory" _
    (Destination As Any, ByVal Source As Long, ByVal Length As Long)
Private Declare Function GetModuleHandle Lib "kernel32" Alias "GetModuleHandleA" _
    (ByVal lpModuleName As String) As Long
Private Declare Function FindWindow Lib "user32" Alias "FindWindowA" _
    (ByVal lpClassName As String, ByVal lpWindowName As String) As Long
Private Declare Function GetWindowRect Lib "user32" (ByVal hwnd As Long, lpRect As RECT_API) As Long
Private Declare Function GetAsyncKeyState Lib "user32" (ByVal vKey As Long) As Integer
Private mHook As Long
Private mHwndForm As Long
#End If

'===============================================================================
'  MACROS PÚBLICAS
'===============================================================================
Public Sub InsertarImagen()
    Dim f As Object, frm As Object
    ' Si ya está abierto, solo se muestra
    For Each f In VBA.UserForms
        If f.Name = FORM_NAME Then
            f.Show vbModeless
            Exit Sub
        End If
    Next f
    On Error Resume Next
    Set frm = VBA.UserForms.Add(FORM_NAME)
    On Error GoTo 0
    If frm Is Nothing Then
        MsgBox "No se encontró el formulario """ & FORM_NAME & """." & vbCrLf & vbCrLf & _
               "Ejecute primero la macro InstalarFormularioImagen (solo una vez).", _
               vbExclamation, TITULO
        Exit Sub
    End If
    frm.Show vbModeless
End Sub

Public Sub InstalarFormularioImagen()
    Dim vbp As Object, comp As Object, d As Object, c As Object, f As Object
    Dim n As Long, actualizar As Boolean

    On Error Resume Next
    Set vbp = ThisWorkbook.VBProject
    n = vbp.VBComponents.Count
    If Err.Number <> 0 Or vbp Is Nothing Then
        On Error GoTo 0
        MsgBox "Excel no permite que la macro cree el formulario." & vbCrLf & vbCrLf & _
               "Active (solo para este paso):" & vbCrLf & _
               "Archivo > Opciones > Centro de confianza > Configuración del Centro de " & _
               "confianza > Configuración de macros > ""Confiar en el acceso al modelo de " & _
               "objetos de proyectos de VBA""." & vbCrLf & vbCrLf & _
               "Luego vuelva a ejecutar InstalarFormularioImagen.", vbExclamation, TITULO
        Exit Sub
    End If
    Set comp = vbp.VBComponents(FORM_NAME)
    Err.Clear
    On Error GoTo 0
    If vbp.Protection = 1 Then
        MsgBox "El proyecto de VBA está protegido con contraseña. Desbloquéelo primero.", _
               vbExclamation, TITULO
        Exit Sub
    End If
    ' Si el formulario está abierto se cierra antes de modificarlo
    For Each f In VBA.UserForms
        If f.Name = FORM_NAME Then
            Unload f
            Exit For
        End If
    Next f

    On Error GoTo Fallo
    If comp Is Nothing Then
        Set comp = vbp.VBComponents.Add(3)      ' 3 = vbext_ct_MSForm
        comp.Name = FORM_NAME
    Else
        actualizar = True                       ' ya existía: se actualizan controles y código
    End If
    comp.Properties("Caption") = TITULO
    comp.Properties("Width") = 612
    comp.Properties("Height") = 474
    Set d = comp.Designer

    ' --- Fila 1: carpeta
    Ctl d, "Label", "lblCarpeta", 6, 10, 44, 14, "Carpeta:"
    Ctl d, "TextBox", "txtCarpeta", 52, 6, 380, 20
    Ctl d, "CommandButton", "cmdExaminar", 438, 5, 78, 22, "Examinar..."
    Ctl d, "CommandButton", "cmdActualizar", 520, 5, 78, 22, "Actualizar"
    ' --- Fila 2: buscador
    Ctl d, "Label", "lblBuscar", 6, 36, 44, 14, "Buscar:"
    Ctl d, "TextBox", "txtBuscar", 52, 32, 190, 20
    Ctl d, "CheckBox", "chkSubcarpetas", 252, 33, 124, 18, "Incluir subcarpetas"
    Set c = Ctl(d, "Label", "lblCantidad", 380, 36, 218, 14)
    c.TextAlign = 3                              ' derecha
    ' --- Lista y vista previa
    Set c = Ctl(d, "ListBox", "lstArchivos", 6, 60, 296, 250)
    c.ColumnCount = 2
    c.ColumnWidths = "280;0"                     ' 2ª columna oculta = ruta completa
    c.IntegralHeight = False
    c.Font.Size = 10
    Set c = Ctl(d, "Image", "imgPreview", 310, 60, 288, 224)
    c.PictureSizeMode = 3                        ' zoom (mantiene proporción)
    c.BorderStyle = 1
    c.BackColor = &HFFFFFF
    Set c = Ctl(d, "Label", "lblInfo", 310, 288, 288, 26)
    c.WordWrap = True
    ' --- Opciones de tamaño
    Ctl d, "Label", "lblTamano", 6, 320, 40, 14, "Tamaño:"
    Set c = Ctl(d, "ComboBox", "cboTamano", 46, 316, 132, 20)
    c.Style = 2                                  ' lista desplegable
    c.ListWidth = 250
    Ctl d, "Label", "lblMedida", 186, 320, 58, 14, "Medida (cm):"
    Ctl d, "TextBox", "txtMedida", 246, 316, 44, 20
    Ctl d, "Label", "lblMargen", 300, 320, 62, 14, "Margen (pt):"
    Ctl d, "TextBox", "txtMargen", 362, 316, 36, 20
    Ctl d, "CheckBox", "chkVista", 412, 317, 186, 18, "Mostrar vista previa"
    Ctl d, "CheckBox", "chkBajar", 6, 342, 250, 18, "Bajar a la celda siguiente al insertar"
    Ctl d, "CheckBox", "chkReemplazar", 262, 342, 336, 18, "Reemplazar la imagen que ya esté en la celda"
    Ctl d, "CheckBox", "chkFilas", 6, 362, 592, 18, _
        "Insertar filas para que la imagen tenga su propio espacio (desplaza hacia abajo lo que hay debajo)"
    Ctl d, "CheckBox", "chkAutoCAD", 6, 382, 592, 18, _
        "Recibir capturas de AutoCAD (las inserta en la celda activa con estas opciones)"
    ' --- Estado y botones
    Set c = Ctl(d, "Label", "lblEstado", 6, 414, 404, 28)
    c.WordWrap = True
    Ctl d, "CommandButton", "cmdInsertar", 420, 412, 100, 24, "Insertar (Enter)"
    Set c = Ctl(d, "CommandButton", "cmdCerrar", 526, 412, 72, 24, "Cerrar")
    c.Cancel = True                              ' Esc cierra

    With comp.CodeModule
        If .CountOfLines > 0 Then .DeleteLines 1, .CountOfLines
        .AddFromString CodigoFormulario()
    End With

    MsgBox "Formulario """ & FORM_NAME & """ " & IIf(actualizar, "actualizado", "creado") & "." & _
           vbCrLf & vbCrLf & _
           "Guarde el libro (.xlsm o PERSONAL.XLSB) y ejecute InsertarImagen." & vbCrLf & _
           "Ya puede desactivar ""Confiar en el acceso al modelo de objetos de proyectos de VBA"".", _
           vbInformation, TITULO
    Exit Sub

Fallo:
    MsgBox "No se pudo crear el formulario: " & Err.Description & vbCrLf & vbCrLf & _
           "Si quedó un formulario a medias en el editor de VBA, quítelo y vuelva a intentarlo.", _
           vbCritical, TITULO
End Sub

'===============================================================================
'  RECEPCIÓN DESDE AUTOCAD
'  La llama ExportarImagen.lsp con Application.Run. El texto que devuelve se
'  muestra en la línea de comandos de AutoCAD como confirmación.
'===============================================================================
Public Function RecibirImagen(ByVal ruta As String, _
                           Optional ByVal anchoPx As Double = 0, _
                           Optional ByVal altoPx As Double = 0, _
                           Optional ByVal dwg As String = "") As String
    Dim frm As Object, o As OpcIns, ok As Boolean, msg As String, acepta As Boolean
    Dim carpeta As String

    On Error GoTo Fallo
    ruta = NormalizarRuta(ruta)
    If Len(Dir$(ruta)) = 0 Then
        RecibirImagen = "no se encontró el archivo " & ruta
        Exit Function
    End If
    If Not EsImagen(ruta) Then
        RecibirImagen = "tipo de archivo no admitido: " & NombreArchivo(ruta)
        Exit Function
    End If

    Set frm = FormularioAbierto()
    If frm Is Nothing Then
        ' Sin formulario: configuración guardada, inserción inmediata
        If LeerNum("AutoCAD", 1, 0, 1) = 0 Then
            RecibirImagen = "recepción desactivada (casilla 'Recibir capturas de AutoCAD')"
            Exit Function
        End If
        o = OpcGuardadas()
    Else
        acepta = True
        On Error Resume Next
        acepta = CBool(frm.chkAutoCAD.Value)
        On Error GoTo Fallo
        If Not acepta Then
            RecibirImagen = "recepción desactivada en el formulario " & TITULO
            Exit Function
        End If
        o = OpcDeForm(frm)
    End If
    If (o.Modo = 1 Or o.Modo = 2) And o.Medida <= 0 Then o.Modo = 3   ' sin medida: original

    msg = InsertarArchivo(ruta, o, ok)

    ' Con formulario abierto: estado y lista al día, sin vista previa (rápido)
    If Not frm Is Nothing Then
        frm.lblEstado.Caption = msg
        carpeta = Left$(ruta, InStrRev(ruta, "\") - 1)
        If mTotal > 0 And StrComp(carpeta, mCarpeta, vbTextCompare) = 0 Then
            mSinPreview = True
            AgregarALista ruta
            IMG_Filtrar frm
            SeleccionarEnLista frm, ruta
            mSinPreview = False
        End If
    End If
    RecibirImagen = msg
    Exit Function

Fallo:
    mCargando = False
    mSinPreview = False
    RecibirImagen = "error en la macro: " & Err.Description
End Function

' Mismo comportamiento con un nombre general

Private Function OpcDeForm(frm As Object) As OpcIns
    Dim o As OpcIns
    o.Modo = frm.cboTamano.ListIndex
    If o.Modo < 0 Then o.Modo = 3
    o.Medida = Numero(frm.txtMedida.Value)
    o.Margen = Numero(frm.txtMargen.Value)
    If o.Margen < 0 Then o.Margen = 0
    o.Bajar = CBool(frm.chkBajar.Value)
    o.Reemplazar = CBool(frm.chkReemplazar.Value)
    o.Filas = CBool(frm.chkFilas.Value)
    OpcDeForm = o
End Function

Private Function OpcGuardadas() As OpcIns
    Dim o As OpcIns
    o.Modo = LeerNum("Modo", 0, 0, 4)
    o.Medida = Numero(GetSetting(APP_REG, SEC_REG, "Medida", "2"))
    o.Margen = Numero(GetSetting(APP_REG, SEC_REG, "Margen", "2"))
    If o.Margen < 0 Then o.Margen = 0
    o.Bajar = (LeerNum("Bajar", 0, 0, 1) = 1)
    o.Reemplazar = (LeerNum("Reemplazar", 0, 0, 1) = 1)
    o.Filas = (LeerNum("Filas", 0, 0, 1) = 1)
    OpcGuardadas = o
End Function

' Agrega un archivo a la lista en memoria (si no estaba) y la reordena
Private Sub AgregarALista(ByVal ruta As String)
    Dim i As Long, base As String
    For i = 1 To mTotal
        If StrComp(mRuta(i), ruta, vbTextCompare) = 0 Then Exit Sub
    Next i
    base = mCarpeta
    If Right$(base, 1) <> "\" Then base = base & "\"
    mTotal = mTotal + 1
    If mTotal > UBound(mNom) Then
        ReDim Preserve mNom(1 To mTotal * 2)
        ReDim Preserve mRuta(1 To mTotal * 2)
    End If
    mRuta(mTotal) = ruta
    mNom(mTotal) = Mid$(ruta, Len(base) + 1)
    If mTotal > 1 Then OrdenarLista 1, mTotal
End Sub

Private Sub SeleccionarEnLista(frm As Object, ByVal ruta As String)
    Dim i As Long
    With frm.lstArchivos
        For i = 0 To .ListCount - 1
            If StrComp(.List(i, 1), ruta, vbTextCompare) = 0 Then
                .ListIndex = i
                Exit Sub
            End If
        Next i
    End With
End Sub

Private Function FormularioAbierto() As Object
    Dim f As Object
    For Each f In VBA.UserForms
        If f.Name = FORM_NAME Then
            Set FormularioAbierto = f
            Exit Function
        End If
    Next f
End Function

'===============================================================================
'  CONSTRUCCIÓN DEL FORMULARIO
'===============================================================================
Private Function Ctl(d As Object, ByVal tipo As String, ByVal nombre As String, _
                     ByVal x As Single, ByVal y As Single, ByVal w As Single, ByVal h As Single, _
                     Optional ByVal texto As String = "") As Object
    Dim c As Object
    On Error Resume Next
    Set c = d.Controls(nombre)                  ' al actualizar se reutiliza el control
    On Error GoTo 0
    If c Is Nothing Then Set c = d.Controls.Add("Forms." & tipo & ".1", nombre, True)
    c.Left = x: c.Top = y: c.Width = w: c.Height = h
    If Len(texto) > 0 Then c.Caption = texto
    Set Ctl = c
End Function

' Código del formulario: solo eventos que llaman a este módulo
Private Function CodigoFormulario() As String
    Dim s As String
    s = L("Option Explicit")
    s = s & L("")
    s = s & L("Private Sub UserForm_Initialize()")
    s = s & L("    IMG_FormInicializar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub UserForm_QueryClose(Cancel As Integer, CloseMode As Integer)")
    s = s & L("    IMG_FormCerrar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub cmdExaminar_Click()")
    s = s & L("    IMG_Examinar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub cmdActualizar_Click()")
    s = s & L("    IMG_CargarCarpeta Me, True")
    s = s & L("End Sub")
    s = s & L("Private Sub txtCarpeta_KeyDown(ByVal KeyCode As MSForms.ReturnInteger, ByVal Shift As Integer)")
    s = s & L("    If KeyCode = vbKeyReturn Then")
    s = s & L("        KeyCode = 0")
    s = s & L("        IMG_CargarCarpeta Me, True")
    s = s & L("    End If")
    s = s & L("End Sub")
    s = s & L("Private Sub txtCarpeta_AfterUpdate()")
    s = s & L("    IMG_CargarCarpeta Me, False")
    s = s & L("End Sub")
    s = s & L("Private Sub txtBuscar_Change()")
    s = s & L("    IMG_Filtrar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub txtBuscar_KeyDown(ByVal KeyCode As MSForms.ReturnInteger, ByVal Shift As Integer)")
    s = s & L("    Select Case KeyCode")
    s = s & L("    Case vbKeyReturn")
    s = s & L("        KeyCode = 0")
    s = s & L("        IMG_Insertar Me")
    s = s & L("    Case vbKeyDown, vbKeyUp, vbKeyPageDown, vbKeyPageUp")
    s = s & L("        IMG_TeclaLista Me, KeyCode")
    s = s & L("        KeyCode = 0")
    s = s & L("    End Select")
    s = s & L("End Sub")
    s = s & L("Private Sub chkSubcarpetas_Click()")
    s = s & L("    IMG_CargarCarpeta Me, True")
    s = s & L("End Sub")
    s = s & L("Private Sub chkVista_Click()")
    s = s & L("    IMG_ActualizarPreview Me")
    s = s & L("End Sub")
    s = s & L("Private Sub cboTamano_Change()")
    s = s & L("    IMG_ActualizarOpciones Me")
    s = s & L("End Sub")
    s = s & L("Private Sub lstArchivos_Change()")
    s = s & L("    IMG_ActualizarPreview Me")
    s = s & L("End Sub")
    s = s & L("Private Sub lstArchivos_DblClick(ByVal Cancel As MSForms.ReturnBoolean)")
    s = s & L("    IMG_Insertar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub lstArchivos_KeyDown(ByVal KeyCode As MSForms.ReturnInteger, ByVal Shift As Integer)")
    s = s & L("    If KeyCode = vbKeyReturn Then")
    s = s & L("        KeyCode = 0")
    s = s & L("        IMG_Insertar Me")
    s = s & L("    End If")
    s = s & L("End Sub")
    s = s & L("Private Sub UserForm_MouseMove(ByVal Button As Integer, ByVal Shift As Integer, ByVal X As Single, ByVal Y As Single)")
    s = s & L("    IMG_RuedaActivar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub lstArchivos_MouseMove(ByVal Button As Integer, ByVal Shift As Integer, ByVal X As Single, ByVal Y As Single)")
    s = s & L("    IMG_RuedaActivar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub imgPreview_MouseMove(ByVal Button As Integer, ByVal Shift As Integer, ByVal X As Single, ByVal Y As Single)")
    s = s & L("    IMG_RuedaActivar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub cmdInsertar_Click()")
    s = s & L("    IMG_Insertar Me")
    s = s & L("End Sub")
    s = s & L("Private Sub cmdCerrar_Click()")
    s = s & L("    Unload Me")
    s = s & L("End Sub")
    CodigoFormulario = s
End Function

Private Function L(ByVal s As String) As String
    L = s & vbCrLf
End Function

'===============================================================================
'  EVENTOS DEL FORMULARIO (públicos para que el formulario los llame;
'  no aparecen en Alt+F8 porque reciben parámetros)
'===============================================================================
Public Sub IMG_FormInicializar(frm As Object)
    mCargando = True
    With frm
        .cboTamano.Clear
        .cboTamano.AddItem "Ajustar a la celda"
        .cboTamano.AddItem "Alto fijo (cm)"
        .cboTamano.AddItem "Ancho fijo (cm)"
        .cboTamano.AddItem "Tamaño original"
        .cboTamano.AddItem "Original, reducido al ancho de impresión"
        .cboTamano.ListIndex = LeerNum("Modo", 0, 0, 4)
        .txtMedida.Value = GetSetting(APP_REG, SEC_REG, "Medida", "2")
        .txtMargen.Value = GetSetting(APP_REG, SEC_REG, "Margen", "2")
        .chkSubcarpetas.Value = (LeerNum("Subcarpetas", 0, 0, 1) = 1)
        .chkVista.Value = (LeerNum("Vista", 1, 0, 1) = 1)
        .chkBajar.Value = (LeerNum("Bajar", 0, 0, 1) = 1)
        .chkReemplazar.Value = (LeerNum("Reemplazar", 0, 0, 1) = 1)
        .chkFilas.Value = (LeerNum("Filas", 0, 0, 1) = 1)
        On Error Resume Next                    ' el formulario antiguo no tiene esta casilla
        .chkAutoCAD.Value = (LeerNum("AutoCAD", 1, 0, 1) = 1)
        On Error GoTo 0
        .txtCarpeta.Value = GetSetting(APP_REG, SEC_REG, "Carpeta", "")
        .lblInfo.Caption = ""
        .lblCantidad.Caption = ""
        .lblEstado.Caption = "Elija una celda y haga doble clic (o Enter) sobre un archivo."
    End With
    mCarpeta = ""
    mMostrada = ""
    mUltIdx = -1
    mDir = 1
    mCargando = False
    LimpiarCache
    IMG_ActualizarOpciones frm
    If Len(frm.txtCarpeta.Value) > 0 Then IMG_CargarCarpeta frm, True
End Sub

Public Sub IMG_FormCerrar(frm As Object)
    GuardarConfig frm
    LiberarTemporales
End Sub

Public Sub IMG_ActualizarOpciones(frm As Object)
    Dim fijo As Boolean
    If mCargando Then Exit Sub
    fijo = (frm.cboTamano.ListIndex = 1 Or frm.cboTamano.ListIndex = 2)
    frm.txtMedida.Enabled = fijo
    frm.lblMedida.Enabled = fijo
End Sub

Public Sub IMG_Examinar(frm As Object)
    Dim fd As FileDialog
    Set fd = Application.FileDialog(msoFileDialogFolderPicker)
    fd.Title = "Elija la carpeta con las imágenes"
    If Len(mCarpeta) > 0 Then fd.InitialFileName = mCarpeta & "\"
    If fd.Show = -1 Then
        frm.txtCarpeta.Value = fd.SelectedItems(1)
        IMG_CargarCarpeta frm, True
    End If
End Sub

Public Sub IMG_CargarCarpeta(frm As Object, ByVal forzar As Boolean)
    Dim fso As Object, ruta As String, archivoSel As String, base As String, i As Long

    If mCargando Then Exit Sub
    ruta = NormalizarRuta(CStr(frm.txtCarpeta.Value))
    If Len(ruta) = 0 Then
        frm.lblEstado.Caption = "Escriba o pegue la ruta de una carpeta, o use Examinar..."
        Exit Sub
    End If
    Set fso = CreateObject("Scripting.FileSystemObject")
    ' Si pegaron la ruta de una imagen, se abre su carpeta y se marca el archivo
    If EsImagen(ruta) And fso.FileExists(ruta) Then
        archivoSel = ruta
        ruta = fso.GetParentFolderName(ruta)
    End If
    If Not fso.FolderExists(ruta) Then
        frm.lblEstado.Caption = "No se encuentra la carpeta: " & ruta
        Exit Sub
    End If
    If Not forzar And Len(archivoSel) = 0 And StrComp(ruta, mCarpeta, vbTextCompare) = 0 Then Exit Sub

    mCargando = True
    frm.txtCarpeta.Value = ruta
    mCargando = False

    Application.Cursor = xlWait
    mTotal = 0
    ReDim mNom(1 To 64)
    ReDim mRuta(1 To 64)
    base = ruta
    If Right$(base, 1) <> "\" Then base = base & "\"
    ListarImagenes fso.GetFolder(ruta), Len(base), CBool(frm.chkSubcarpetas.Value)
    If mTotal > 1 Then OrdenarLista 1, mTotal
    Application.Cursor = xlDefault

    mCarpeta = ruta
    SaveSetting APP_REG, SEC_REG, "Carpeta", mCarpeta
    IMG_Filtrar frm

    If Len(archivoSel) > 0 Then
        With frm.lstArchivos
            For i = 0 To .ListCount - 1
                If StrComp(.List(i, 1), archivoSel, vbTextCompare) = 0 Then
                    .ListIndex = i
                    Exit For
                End If
            Next i
        End With
    End If
    frm.lblEstado.Caption = mTotal & " imagen(es). Doble clic o Enter para insertar en la celda activa."
End Sub

Public Sub IMG_Filtrar(frm As Object)
    Dim txt As String, palabras() As String, i As Long, j As Long, k As Long
    Dim idx() As Long, arr() As Variant, ok As Boolean

    If mCargando Then Exit Sub
    txt = Trim$(CStr(frm.txtBuscar.Value))
    palabras = Split(txt, " ")
    If mTotal > 0 Then ReDim idx(1 To mTotal)
    For i = 1 To mTotal
        ok = True
        For j = 0 To UBound(palabras)
            If Len(palabras(j)) > 0 Then
                If InStr(1, mNom(i), palabras(j), vbTextCompare) = 0 Then ok = False: Exit For
            End If
        Next j
        If ok Then
            k = k + 1
            idx(k) = i
        End If
    Next i

    mCargando = True
    frm.lstArchivos.Clear
    If k > 0 Then
        ReDim arr(0 To k - 1, 0 To 1)
        For i = 1 To k
            arr(i - 1, 0) = mNom(idx(i))
            arr(i - 1, 1) = mRuta(idx(i))
        Next i
        frm.lstArchivos.List = arr
    End If
    mCargando = False

    frm.lblCantidad.Caption = k & " de " & mTotal & " archivos"
    If k > 0 Then
        frm.lstArchivos.ListIndex = 0        ' dispara la vista previa
    Else
        IMG_ActualizarPreview frm
    End If
End Sub

Public Sub IMG_ActualizarPreview(frm As Object)
    ' Muestra al instante lo que ya está en caché; lo demás se genera en diferido
    ' (Application.OnTime) para que flechas y rueda no esperen a cada imagen.
    Dim ruta As String, jpg As String, w As Double, h As Double, idx As Long

    If mCargando Or mSinPreview Then Exit Sub
    ruta = RutaSeleccionada(frm)
    idx = frm.lstArchivos.ListIndex
    If idx > mUltIdx Then
        mDir = 1
    ElseIf idx < mUltIdx Then
        mDir = -1
    End If
    mUltIdx = idx
    mPrecarga = 0
    If Len(ruta) = 0 Then
        mMostrada = ""
        Set frm.imgPreview.Picture = Nothing
        frm.lblInfo.Caption = ""
        Exit Sub
    End If
    If StrComp(ruta, mMostrada, vbTextCompare) = 0 And CBool(frm.chkVista.Value) Then Exit Sub
    mMostrada = ""
    If Not CBool(frm.chkVista.Value) Then
        Set frm.imgPreview.Picture = Nothing
        frm.lblInfo.Caption = NombreArchivo(ruta)
        Exit Sub
    End If
    If BuscarPreview(ruta, frm.imgPreview.Width, frm.imgPreview.Height, jpg, w, h, True) Then
        MostrarPreview frm, ruta, jpg, w, h
    Else
        Set frm.imgPreview.Picture = Nothing
        frm.lblInfo.Caption = NombreArchivo(ruta) & vbCrLf & "Generando vista previa..."
    End If
    ProgramarTrabajo                           ' genera lo que falte y precarga vecinos
End Sub

Private Sub MostrarPreview(frm As Object, ByVal ruta As String, ByVal jpg As String, _
                           ByVal w As Double, ByVal h As Double)
    Dim info As String, pic As Object
    info = NombreArchivo(ruta)
    If Len(jpg) > 0 Then
        On Error Resume Next
        Set pic = LoadPicture(jpg)
        If Err.Number <> 0 Then Set pic = Nothing
        On Error GoTo 0
        If pic Is Nothing And StrComp(jpg, ruta, vbTextCompare) <> 0 Then
            On Error Resume Next                ' archivo de caché dañado: se rehace luego
            Kill jpg
            On Error GoTo 0
            Set mCache = Nothing
        End If
    End If
    If w <= 0 And Not pic Is Nothing Then
        w = pic.Width * 72 / 2540: h = pic.Height * 72 / 2540     ' HiMetric -> pt
    End If
    If w > 0 And h > 0 Then
        info = info & vbCrLf & "Tamaño original: " & Format(w / PT_CM, "0.0") & " × " & _
               Format(h / PT_CM, "0.0") & " cm"
    End If
    If pic Is Nothing Then info = info & IIf(w > 0, " (sin vista previa)", vbCrLf & "Vista previa no disponible")
    Set frm.imgPreview.Picture = pic
    frm.lblInfo.Caption = info
    mMostrada = ruta
End Sub

' Flechas desde el cuadro de búsqueda: mueven la selección sin perder el foco
Public Sub IMG_TeclaLista(frm As Object, ByVal tecla As Integer)
    Select Case tecla
    Case vbKeyDown: MoverSeleccion frm, 1
    Case vbKeyUp: MoverSeleccion frm, -1
    Case vbKeyPageDown: MoverSeleccion frm, FilasVisibles(frm)
    Case vbKeyPageUp: MoverSeleccion frm, -FilasVisibles(frm)
    End Select
End Sub

Private Sub MoverSeleccion(frm As Object, ByVal paso As Long)
    Dim i As Long, vis As Long
    With frm.lstArchivos
        If .ListCount = 0 Or paso = 0 Then Exit Sub
        i = .ListIndex + paso
        If i < 0 Then i = 0
        If i > .ListCount - 1 Then i = .ListCount - 1
        If i = .ListIndex Then Exit Sub
        .ListIndex = i
        vis = FilasVisibles(frm)                ' mantiene la fila a la vista
        If i < .TopIndex Then
            .TopIndex = i
        ElseIf i > .TopIndex + vis - 1 Then
            .TopIndex = i - vis + 1
        End If
    End With
End Sub

' Rueda: desplaza la vista de la lista sin cambiar la imagen seleccionada
Private Sub DesplazarLista(frm As Object, ByVal filas As Long)
    Dim t As Long, maxTop As Long
    With frm.lstArchivos
        If .ListCount = 0 Or filas = 0 Then Exit Sub
        maxTop = .ListCount - FilasVisibles(frm)
        If maxTop < 0 Then maxTop = 0
        t = .TopIndex + filas
        If t < 0 Then t = 0
        If t > maxTop Then t = maxTop
        If t <> .TopIndex Then .TopIndex = t
    End With
End Sub

Private Function FilasVisibles(frm As Object) As Long
    Dim fila As Double
    fila = frm.lstArchivos.Font.Size * 1.25
    If fila <= 0 Then fila = 12
    FilasVisibles = Int((frm.lstArchivos.Height - 4) / fila)
    If FilasVisibles < 1 Then FilasVisibles = 1
End Function

'-------------------------------------------------------------------------------
'  Trabajo diferido: vista previa pendiente y precarga de las imágenes vecinas
'-------------------------------------------------------------------------------
Private Sub ProgramarTrabajo()
    If mProgramado Then Exit Sub
    mProgramado = True
    On Error Resume Next
    Application.OnTime Now, "'" & Replace(ThisWorkbook.Name, "'", "''") & "'!IMG_TrabajoPendiente"
    If Err.Number <> 0 Then mProgramado = False
End Sub

' (el parámetro opcional solo sirve para que no aparezca en la lista de Alt+F8)
Public Sub IMG_TrabajoPendiente(Optional ByVal oculto As Boolean)
    Dim frm As Object, ruta As String, jpg As String, w As Double, h As Double
    Dim bw As Double, bh As Double, i As Long

    mProgramado = False
    Set frm = FormularioAbierto()
    If frm Is Nothing Then Exit Sub
    If mCargando Or mSinPreview Then Exit Sub
    If Not CBool(frm.chkVista.Value) Then Exit Sub
    If Navegando() Then                        ' el usuario sigue navegando: esperar
        ProgramarTrabajo
        Exit Sub
    End If
    bw = frm.imgPreview.Width: bh = frm.imgPreview.Height

    ruta = RutaSeleccionada(frm)
    If Len(ruta) > 0 And StrComp(ruta, mMostrada, vbTextCompare) <> 0 Then
        If Not BuscarPreview(ruta, bw, bh, jpg, w, h, True) Then jpg = GenerarPreview(ruta, bw, bh, w, h)
        If StrComp(RutaSeleccionada(frm), ruta, vbTextCompare) = 0 Then MostrarPreview frm, ruta, jpg, w, h
        ProgramarTrabajo
        Exit Sub
    End If

    ' Precarga: una imagen por turno, en el sentido en que se avanza
    With frm.lstArchivos
        If .ListIndex < 0 Then Exit Sub
        Do While mPrecarga < 4
            mPrecarga = mPrecarga + 1
            i = .ListIndex + mDir * Choose(mPrecarga, 1, 2, -1, 3)
            If i >= 0 And i < .ListCount Then
                ruta = CStr(.List(i, 1))
                If EsDirecta(ruta) Then
                    ' el control Image la carga al instante: no hace falta precargar
                ElseIf Not BuscarPreview(ruta, bw, bh, jpg, w, h, False) Then
                    GenerarPreview ruta, bw, bh, w, h
                    ProgramarTrabajo
                    Exit Sub
                End If
            End If
        Loop
    End With
End Sub


Public Sub IMG_Insertar(frm As Object)
    Dim ruta As String, o As OpcIns, ok As Boolean

    ruta = RutaSeleccionada(frm)
    If Len(ruta) = 0 Then
        frm.lblEstado.Caption = "Seleccione un archivo de la lista."
        Exit Sub
    End If
    o = OpcDeForm(frm)
    If (o.Modo = 1 Or o.Modo = 2) And o.Medida <= 0 Then
        frm.lblEstado.Caption = "Escriba una medida en cm mayor que 0."
        Exit Sub
    End If
    frm.lblEstado.Caption = InsertarArchivo(ruta, o, ok)
End Sub

' Inserta el archivo en la celda activa con las opciones o. Devuelve el texto
' de estado; ok = True si se insertó.
Private Function InsertarArchivo(ByVal ruta As String, o As OpcIns, ok As Boolean) As String
    Dim ws As Worksheet, cel As Range, shp As Shape, msg As String
    Dim modo As Long, medida As Double, margen As Double, w As Double, h As Double, f As Double
    Dim limDer As Double, anchoUtil As Double, filas As Long
    Dim scrPrev As Boolean, evPrev As Boolean, calcPrev As Long

    ok = False
    If ActiveWorkbook Is Nothing Then
        InsertarArchivo = "No hay ningún libro abierto en Excel."
        Exit Function
    End If
    If Not TypeOf ActiveSheet Is Worksheet Then
        InsertarArchivo = "La hoja activa no es una hoja de cálculo."
        Exit Function
    End If
    Set ws = ActiveSheet
    If ws.ProtectDrawingObjects Then
        InsertarArchivo = "La hoja """ & ws.Name & """ está protegida. Desprotéjala para insertar."
        Exit Function
    End If

    Set cel = ActiveCell.MergeArea
    modo = o.Modo
    medida = o.Medida
    margen = o.Margen

    ' Sin repintar, sin eventos y (si se insertan filas) sin recalcular
    scrPrev = Application.ScreenUpdating
    evPrev = Application.EnableEvents
    calcPrev = Application.Calculation
    Application.ScreenUpdating = False
    Application.EnableEvents = False
    On Error GoTo Fallo

    If o.Reemplazar Then QuitarImagenesCelda ws, cel
    ' El borde derecho imprimible se calcula antes de insertar la imagen
    If modo = 4 Then limDer = LimiteDerechoImpresion(ws, cel.Left + margen)

    ' -1, -1 = tamaño original del archivo; LinkToFile = No, SaveWithDocument = Sí
    Set shp = ws.Shapes.AddPicture(ruta, msoFalse, msoTrue, cel.Left, cel.Top, -1, -1)
    w = shp.Width: h = shp.Height
    Select Case modo
        Case 0      ' ajustar dentro de la celda, manteniendo la proporción
            f = MinD(MaxD(cel.Width - 2 * margen, 1) / w, MaxD(cel.Height - 2 * margen, 1) / h)
        Case 1      ' alto fijo
            f = medida * PT_CM / h
        Case 2      ' ancho fijo
            f = medida * PT_CM / w
        Case 4      ' original, reducido solo si pasa el margen derecho de impresión
            f = 1
            anchoUtil = limDer - (cel.Left + margen) - margen
            If anchoUtil > 0 And w > anchoUtil Then f = anchoUtil / w
        Case Else   ' original
            f = 1
    End Select
    If f <> 1 Then
        shp.LockAspectRatio = msoFalse
        shp.Width = w * f
        shp.Height = h * f
    End If
    shp.LockAspectRatio = msoTrue
    If modo = 0 Then
        shp.Left = cel.Left + (cel.Width - shp.Width) / 2
        shp.Top = cel.Top + (cel.Height - shp.Height) / 2
    Else
        shp.Left = cel.Left + margen
        shp.Top = cel.Top + margen
    End If

    ' Insertar filas debajo para que la imagen tenga su propio espacio
    If o.Filas And modo <> 0 Then
        filas = FilasNecesarias(ws, cel, shp.Top + shp.Height + margen - cel.Top)
        If filas > 0 Then
            Application.Calculation = xlCalculationManual
            shp.Placement = xlFreeFloating          ' que no se estire al insertar las filas
            With ws.Rows(cel.Row + cel.Rows.Count).Resize(filas)
                .Insert Shift:=xlDown
            End With
            ws.Rows(cel.Row + cel.Rows.Count).Resize(filas).RowHeight = ws.StandardHeight
            shp.Top = cel.Top + margen
        End If
    End If
    shp.Placement = xlMoveAndSize

    On Error Resume Next
    shp.Name = "IMG " & NombreSinExtension(NombreArchivo(ruta))
    shp.AlternativeText = NombreArchivo(ruta)
    On Error GoTo Fallo

    ok = True
    msg = "Insertado """ & NombreArchivo(ruta) & """ en " & cel.Cells(1, 1).Address(False, False)
    If filas > 0 Then msg = msg & " (+" & filas & " filas)"
    If modo = 4 Then
        msg = msg & IIf(f < 1, " (reducido a ", " (cabe; ancho útil ") & _
              Format(IIf(f < 1, shp.Width, anchoUtil) / PT_CM, "0.0") & " cm)"
    End If
    msg = msg & "."

Salir:
    On Error Resume Next
    If Application.Calculation <> calcPrev Then Application.Calculation = calcPrev
    Application.EnableEvents = evPrev
    Application.ScreenUpdating = scrPrev
    InsertarArchivo = msg
    If ok And o.Bajar Then cel.Offset(cel.Rows.Count + filas, 0).Cells(1, 1).Select
    Exit Function

Fallo:
    msg = "No se pudo insertar: " & Err.Description
    Resume Salir
End Function

'===============================================================================
'  LISTA DE ARCHIVOS
'===============================================================================
Private Sub ListarImagenes(fld As Object, ByVal lenBase As Long, ByVal recursivo As Boolean)
    Dim archivos As Object, subs As Object, f As Object, sf As Object

    On Error Resume Next
    Set archivos = fld.Files
    On Error GoTo 0
    If Not archivos Is Nothing Then
        For Each f In archivos
            If EsImagen(f.Name) Then
                mTotal = mTotal + 1
                If mTotal > UBound(mNom) Then
                    ReDim Preserve mNom(1 To mTotal * 2)
                    ReDim Preserve mRuta(1 To mTotal * 2)
                End If
                mRuta(mTotal) = f.Path
                mNom(mTotal) = Mid$(f.Path, lenBase + 1)
            End If
        Next f
    End If

    If recursivo Then
        On Error Resume Next
        Set subs = fld.SubFolders
        On Error GoTo 0
        If Not subs Is Nothing Then
            For Each sf In subs
                ListarImagenes sf, lenBase, True
            Next sf
        End If
    End If
End Sub

Private Sub OrdenarLista(ByVal lo As Long, ByVal hi As Long)   ' quicksort por nombre
    Dim i As Long, j As Long, p As String, t As String
    i = lo: j = hi
    p = mNom((lo + hi) \ 2)
    Do While i <= j
        Do While StrComp(mNom(i), p, vbTextCompare) < 0
            i = i + 1
        Loop
        Do While StrComp(mNom(j), p, vbTextCompare) > 0
            j = j - 1
        Loop
        If i <= j Then
            t = mNom(i): mNom(i) = mNom(j): mNom(j) = t
            t = mRuta(i): mRuta(i) = mRuta(j): mRuta(j) = t
            i = i + 1: j = j - 1
        End If
    Loop
    If lo < j Then OrdenarLista lo, j
    If i < hi Then OrdenarLista i, hi
End Sub

Private Function RutaSeleccionada(frm As Object) As String
    With frm.lstArchivos
        If .ListIndex >= 0 Then RutaSeleccionada = CStr(.List(.ListIndex, 1))
    End With
End Function

'===============================================================================
'  VISTA PREVIA
'  El control Image no muestra SVG: el archivo se inserta en un gráfico (que se
'  reutiliza) de un libro oculto, se exporta a JPG temporal y ese JPG se carga
'  en el control. Las vistas previas se guardan en caché por archivo y fecha de
'  modificación (si AutoCAD vuelve a exportar el mismo nombre, se regenera).
'===============================================================================
' True si la vista previa está lista sin generarla: archivo pequeño que el control
' Image carga directo, o imagen reducida ya guardada en la caché (memoria o disco).
' jpg = "" con True significa "ya se intentó y no tiene vista previa".
Private Function BuscarPreview(ByVal ruta As String, ByVal boxW As Double, ByVal boxH As Double, _
                               jpg As String, oW As Double, oH As Double, _
                               ByVal directos As Boolean) As Boolean
    Dim clave As String, v As Variant, f As String, p() As String, dirC As String

    jpg = "": oW = 0: oH = 0
    If EsDirecta(ruta) Then
        If directos Then
            jpg = ruta
            BuscarPreview = True
        End If
        Exit Function
    End If
    clave = ClavePreview(ruta, boxW, boxH)
    If Len(clave) = 0 Then Exit Function
    If mCache Is Nothing Then Set mCache = CreateObject("Scripting.Dictionary")
    If mCache.Exists(clave) Then
        v = Split(mCache(clave), "|")
        jpg = v(0): oW = Val(v(1)): oH = Val(v(2))
        BuscarPreview = True
        Exit Function
    End If
    dirC = CarpetaCache()
    If Len(dirC) = 0 Then Exit Function
    f = Dir$(dirC & "\" & clave & "_*.jpg")
    If Len(f) > 0 Then
        p = Split(Left$(f, Len(f) - 4), "_")
        If UBound(p) >= 2 Then
            oW = Val(p(1)) / 100: oH = Val(p(2)) / 100
            jpg = dirC & "\" & f
            mCache(clave) = jpg & "|" & Str$(oW) & "|" & Str$(oH)
            BuscarPreview = True
        End If
    End If
End Function

Private Function GenerarPreview(ByVal ruta As String, ByVal boxW As Double, ByVal boxH As Double, _
                                oW As Double, oH As Double) As String
    Dim co As ChartObject, s As Shape, clave As String, dirC As String
    Dim f As Double, jpg As String, scrPrev As Boolean

    oW = 0: oH = 0
    clave = ClavePreview(ruta, boxW, boxH)
    If mCache Is Nothing Then Set mCache = CreateObject("Scripting.Dictionary")

    scrPrev = Application.ScreenUpdating
    Application.ScreenUpdating = False
    On Error GoTo Fallo

    Set co = GraficoTemporal(boxW, boxH)
    If co Is Nothing Then GoTo Salir
    Set s = DibujarEnGrafico(co, ruta, oW, oH)
    If s Is Nothing Then GoTo Salir
    If oW <= 0 Or oH <= 0 Then GoTo Salir

    f = MinD(boxW / oW, boxH / oH) * 0.94
    s.LockAspectRatio = msoFalse
    s.Width = oW * f
    s.Height = oH * f
    s.Left = (boxW - s.Width) / 2
    s.Top = (boxH - s.Height) / 2

    dirC = CarpetaCache()
    If Len(dirC) > 0 And Len(clave) > 0 Then
        jpg = dirC & "\" & clave & "_" & CLng(oW * 100) & "_" & CLng(oH * 100) & ".jpg"
    Else
        mSeqTmp = mSeqTmp + 1
        jpg = Environ$("TEMP") & "\InsertarImagen_prev_" & mSeqTmp & ".jpg"
    End If
    If co.Chart.Export(jpg, "JPG") Then GenerarPreview = jpg

Salir:
    On Error Resume Next
    If Not s Is Nothing Then s.Delete
    If Not mWbTmp Is Nothing Then mWbTmp.Saved = True
    Application.ScreenUpdating = scrPrev
    ' también se recuerdan los fallos, para no reintentarlos en cada paso
    If Len(clave) > 0 Then mCache(clave) = GenerarPreview & "|" & Str$(oW) & "|" & Str$(oH)
    Exit Function
Fallo:
    Resume Salir
End Function

Private Function ClavePreview(ByVal ruta As String, ByVal boxW As Double, ByVal boxH As Double) As String
    Dim t As String
    On Error Resume Next
    t = LCase$(ruta) & "|" & CStr(CDbl(FileDateTime(ruta))) & "|" & CStr(FileLen(ruta)) & _
        "|" & CLng(boxW) & "x" & CLng(boxH)
    If Err.Number = 0 Then ClavePreview = HashTexto(t)
End Function

' Hash de 64 bits (dos FNV/multiplicativos de 32 bits) en hexadecimal
Private Function HashTexto(ByVal t As String) As String
    Const M32 As Double = 4294967296#
    Dim h1 As Double, h2 As Double, i As Long, c As Long
    h1 = 2166136261#: h2 = 5381
    For i = 1 To Len(t)
        c = AscW(Mid$(t, i, 1)) And &HFFFF&
        h1 = h1 * 31 + c: h1 = h1 - Int(h1 / M32) * M32
        h2 = h2 * 131 + c + i: h2 = h2 - Int(h2 / M32) * M32
    Next i
    HashTexto = Hex8(h1) & Hex8(h2)
End Function

Private Function Hex8(ByVal v As Double) As String
    Dim hi As Long, lo As Long
    hi = Int(v / 65536): lo = v - CDbl(hi) * 65536
    Hex8 = Right$("0000" & Hex$(hi), 4) & Right$("0000" & Hex$(lo), 4)
End Function

Private Function EsDirecta(ByVal ruta As String) As Boolean
    If InStr(EXT_DIRECTA, " " & Extension(ruta) & " ") > 0 Then EsDirecta = (TamArchivo(ruta) <= MAX_DIRECTA)
End Function

' True mientras se mantiene pulsada una flecha de navegación
Private Function Navegando() As Boolean
    Navegando = (GetAsyncKeyState(vbKeyDown) < 0 Or GetAsyncKeyState(vbKeyUp) < 0 Or _
                 GetAsyncKeyState(vbKeyPageDown) < 0 Or GetAsyncKeyState(vbKeyPageUp) < 0)
End Function

Private Function TamArchivo(ByVal ruta As String) As Double
    On Error Resume Next
    TamArchivo = FileLen(ruta)
End Function

Private Function CarpetaCache() As String
    Static dirC As String
    Dim base As String
    If Len(dirC) > 0 Then CarpetaCache = dirC: Exit Function
    On Error Resume Next
    base = Environ$("LOCALAPPDATA")
    If Len(base) = 0 Then base = Environ$("TEMP")
    base = base & "\InsertarImagen"
    If Len(Dir$(base, vbDirectory)) = 0 Then MkDir base
    base = base & "\cache"
    If Len(Dir$(base, vbDirectory)) = 0 Then MkDir base
    If Len(Dir$(base, vbDirectory)) > 0 Then dirC = base
    CarpetaCache = dirC
End Function

' Borra (una vez por sesión) las vistas previas sin usar en DIAS_CACHE días
Private Sub LimpiarCache()
    Dim dirC As String, f As String, viejos As Collection, v As Variant
    If mCacheLimpia Then Exit Sub
    mCacheLimpia = True
    dirC = CarpetaCache()
    If Len(dirC) = 0 Then Exit Sub
    Set viejos = New Collection
    On Error Resume Next
    f = Dir$(dirC & "\*.jpg")
    Do While Len(f) > 0
        If FileDateTime(dirC & "\" & f) < Now - DIAS_CACHE Then viejos.Add dirC & "\" & f
        f = Dir$()
    Loop
    For Each v In viejos
        Kill v
    Next v
End Sub

'-------------------------------------------------------------------------------
'  Rueda del ratón (desplaza la lista): el gancho se instala al pasar el puntero por el formulario
'  y se quita en cuanto sale de él o se cierra el formulario.
'-------------------------------------------------------------------------------
Public Sub IMG_RuedaActivar(frm As Object)
    If mHook <> 0 Then Exit Sub
    mHwndForm = FindWindow("ThunderDFrame", CStr(frm.Caption))
    If mHwndForm = 0 Then Exit Sub
    Set mFrmRueda = frm
    mRueda = 0
    mHook = SetWindowsHookEx(WH_MOUSE_LL, AddressOf IMG_RuedaProc, GetModuleHandle(vbNullString), 0)
End Sub

Private Sub RuedaDesactivar()
    If mHook <> 0 Then UnhookWindowsHookEx mHook
    mHook = 0
    Set mFrmRueda = Nothing
End Sub

#If VBA7 Then
Public Function IMG_RuedaProc(ByVal nCode As Long, ByVal wParam As LongPtr, ByVal lParam As LongPtr) As LongPtr
#Else
Public Function IMG_RuedaProc(ByVal nCode As Long, ByVal wParam As Long, ByVal lParam As Long) As Long
#End If
    Dim d(0 To 2) As Long, r As RECT_API, dentro As Boolean, n As Long
    On Error Resume Next
    If nCode = 0 Then
        CopyMemory d(0), lParam, 12             ' pt.x, pt.y, mouseData
        GetWindowRect mHwndForm, r
        dentro = (d(0) >= r.Left And d(0) < r.Right And d(1) >= r.Top And d(1) < r.Bottom)
        If Not dentro Then
            IMG_RuedaProc = CallNextHookEx(mHook, nCode, wParam, lParam)
            RuedaDesactivar
            Exit Function
        End If
        If wParam = WM_MOUSEWHEEL And Not mFrmRueda Is Nothing Then
            mRueda = mRueda + (d(2) \ 65536)   ' +120 por muesca hacia arriba
            n = mRueda \ 120
            If n <> 0 Then
                mRueda = mRueda - n * 120
                DesplazarLista mFrmRueda, -n * FILAS_RUEDA
            End If
            IMG_RuedaProc = 1                   ' la hoja de detrás no se desplaza
            Exit Function
        End If
    End If
    IMG_RuedaProc = CallNextHookEx(mHook, nCode, wParam, lParam)
End Function


' Pone el SVG dentro del gráfico con su tamaño original (oW x oH).
' Primero directo; si Excel no lo permite, insertándolo en la hoja y pegándolo.
Private Function DibujarEnGrafico(co As ChartObject, ByVal ruta As String, _
                                  oW As Double, oH As Double) As Shape
    Dim s As Shape, tmp As Shape
    On Error Resume Next
    Set s = co.Chart.Shapes.AddPicture(ruta, msoFalse, msoTrue, 0, 0, -1, -1)
    If Err.Number = 0 And Not s Is Nothing Then
        oW = s.Width: oH = s.Height
        Set DibujarEnGrafico = s
        Exit Function
    End If
    Err.Clear
    Set tmp = co.Parent.Shapes.AddPicture(ruta, msoFalse, msoTrue, 0, 0, -1, -1)
    If tmp Is Nothing Then Exit Function
    oW = tmp.Width: oH = tmp.Height
    tmp.CopyPicture xlScreen, xlPicture
    co.Chart.Paste
    tmp.Delete
    If Err.Number <> 0 Or co.Chart.Shapes.Count = 0 Then Exit Function
    Set DibujarEnGrafico = co.Chart.Shapes(co.Chart.Shapes.Count)
End Function

' Gráfico vacío y reutilizable del libro oculto, del tamaño de la vista previa
Private Function GraficoTemporal(ByVal boxW As Double, ByVal boxH As Double) As ChartObject
    Dim ws As Worksheet, n As String, i As Long

    On Error Resume Next
    n = mCo.Name                                   ' falla si ya no existe
    If Len(n) = 0 Then
        Err.Clear
        Set mCo = Nothing
        Set ws = HojaTemporal()
        If ws Is Nothing Then Exit Function
        Set mCo = ws.ChartObjects.Add(0, 0, boxW, boxH)
        With mCo.Chart.ChartArea.Format
            .Fill.Visible = msoTrue
            .Fill.Solid
            .Fill.ForeColor.RGB = RGB(255, 255, 255)
            .Line.Visible = msoFalse
        End With
    End If
    If Abs(mCo.Width - boxW) > 0.5 Then mCo.Width = boxW
    If Abs(mCo.Height - boxH) > 0.5 Then mCo.Height = boxH
    For i = mCo.Chart.Shapes.Count To 1 Step -1      ' restos de una vista anterior
        mCo.Chart.Shapes(i).Delete
    Next i
    Set GraficoTemporal = mCo
End Function

Private Function HojaTemporal() As Worksheet
    Dim winPrev As Window, evPrev As Boolean

    On Error Resume Next
    If Not mWbTmp Is Nothing Then
        Set HojaTemporal = mWbTmp.Worksheets(1)     ' falla si el libro ya no existe
        If Not HojaTemporal Is Nothing Then Exit Function
    End If
    Err.Clear
    Set winPrev = ActiveWindow
    evPrev = Application.EnableEvents
    Application.EnableEvents = False
    Set mWbTmp = Workbooks.Add(xlWBATWorksheet)
    mWbTmp.Windows(1).Visible = False
    mWbTmp.Saved = True
    If Not winPrev Is Nothing Then winPrev.Activate
    Application.EnableEvents = evPrev
    Set HojaTemporal = mWbTmp.Worksheets(1)
End Function

Private Sub LiberarTemporales()
    On Error Resume Next
    RuedaDesactivar
    mMostrada = ""
    Set mCache = Nothing                       ' la caché en disco se conserva
    Set mCo = Nothing
    If Not mWbTmp Is Nothing Then mWbTmp.Close SaveChanges:=False
    Set mWbTmp = Nothing
End Sub

'===============================================================================
'  AUXILIARES
'===============================================================================
' Borra las imágenes cuya esquina superior izquierda cae en la celda (compara
' coordenadas, que es mucho más rápido que TopLeftCell en hojas con muchas formas)
Private Sub QuitarImagenesCelda(ws As Worksheet, cel As Range)
    Dim s As Shape, borrar As Collection, i As Long
    Dim x1 As Double, y1 As Double, x2 As Double, y2 As Double
    x1 = cel.Left - 0.5: y1 = cel.Top - 0.5
    x2 = cel.Left + cel.Width: y2 = cel.Top + cel.Height
    Set borrar = New Collection
    For Each s In ws.Shapes
        If s.Left >= x1 And s.Left < x2 And s.Top >= y1 And s.Top < y2 Then
            Select Case s.Type
                Case msoPicture, msoLinkedPicture, MSO_GRAPHIC
                    borrar.Add s
            End Select
        End If
    Next s
    For i = 1 To borrar.Count
        borrar(i).Delete
    Next i
End Sub

' Cuántas filas de alto estándar hay que agregar debajo de la celda para que
' quepa "altoNecesario" (puntos, medidos desde el borde superior de la celda)
Private Function FilasNecesarias(ws As Worksheet, cel As Range, ByVal altoNecesario As Double) As Long
    Dim extra As Double, est As Double
    extra = altoNecesario - cel.Height
    If extra <= 0.5 Then Exit Function
    est = ws.StandardHeight
    If est <= 0 Then est = 15
    FilasNecesarias = -Int(-extra / est)            ' redondeo hacia arriba
End Function

' Borde derecho imprimible (en puntos de la hoja) de la página en la que cae x.
'  - Ancho útil de la página = papel - margen izquierdo - margen derecho
'    (según orientación), pasado a puntos de la hoja con la escala:
'      * Escala fija (%): ancho útil / escala.
'      * "Ajustar a N páginas de ancho": Excel reduce el área de impresión
'        para que quepa, así que el ancho de página es el mayor entre el ancho
'        útil y (ancho del área de impresión / N).
'  - Las páginas se cuentan desde la primera columna del área de impresión
'    (o la columna A); si x está en la 2ª página, el límite es el de esa página.
'  - Si hay área de impresión, la imagen tampoco pasa de su borde derecho (lo
'    que queda fuera no se imprime).
'  - Si no hay impresora y Excel no da la configuración, usa A4 y 1,78 cm.
Private Function LimiteDerechoImpresion(ws As Worksheet, ByVal x As Double) As Double
    Dim papW As Double, papH As Double, mI As Double, mD As Double, util As Double
    Dim ancho As Double, origen As Double, derArea As Double, t As Double, n As Double
    Dim lim As Double, orient As Long, papel As Long, k As Long
    Dim area As String, z As Variant, ajuste As Variant, rArea As Range

    papel = xlPaperA4
    mI = Application.InchesToPoints(0.7): mD = mI          ' márgenes "Normales" de Excel
    orient = xlPortrait
    On Error Resume Next
    With ws.PageSetup
        papel = .PaperSize
        orient = .Orientation
        t = -1: t = .LeftMargin: If t >= 0 Then mI = t
        t = -1: t = .RightMargin: If t >= 0 Then mD = t
        z = .Zoom
        ajuste = .FitToPagesWide
        area = .PrintArea
    End With
    If Len(area) > 0 Then Set rArea = ws.Range(area).Areas(1)
    On Error GoTo 0

    TamanoPapelPt papel, papW, papH
    If orient = xlLandscape Then
        t = papW: papW = papH: papH = t
    End If
    util = papW - mI - mD
    If util < 36 Then util = 36
    If Not rArea Is Nothing Then
        origen = rArea.Left
        derArea = rArea.Left + rArea.Width
    End If

    ancho = util
    If VarType(z) = vbBoolean Or IsEmpty(z) Then
        ' Ajustar a N páginas de ancho
        n = 1
        If VarType(ajuste) <> vbBoolean And IsNumeric(ajuste) Then
            If ajuste >= 1 Then n = ajuste
        End If
        If derArea > origen Then ancho = MaxD(util, (derArea - origen) / n)
    ElseIf IsNumeric(z) Then
        If z > 0 Then ancho = util / (z / 100)
    End If

    If x > origen Then k = Int((x - origen) / ancho)
    lim = origen + (k + 1) * ancho
    If derArea > 0 And x < derArea And derArea < lim Then
        If derArea - x >= 20 Then lim = derArea
    End If
    LimiteDerechoImpresion = lim
End Function

Private Sub TamanoPapelPt(ByVal papel As Long, w As Double, h As Double)   ' vertical, en puntos
    Select Case papel
        Case xlPaperLetter:    w = 612: h = 792
        Case xlPaperLegal:     w = 612: h = 1008
        Case xlPaperA3:        w = 841.89: h = 1190.55
        Case xlPaperA5:        w = 419.53: h = 595.28
        Case xlPaperB5:        w = 515.91: h = 728.5
        Case xlPaperExecutive: w = 522: h = 756
        Case Else:             w = 595.28: h = 841.89       ' A4
    End Select
End Sub

Private Function NormalizarRuta(ByVal s As String) As String
    s = Trim$(Replace(s, """", ""))          ' "Copiar como ruta de acceso" añade comillas
    s = Replace(s, "/", "\")
    Do While Len(s) > 3 And Right$(s, 1) = "\"
        s = Left$(s, Len(s) - 1)
    Loop
    NormalizarRuta = s
End Function

Private Function Extension(ByVal nombre As String) As String
    Dim p As Long
    p = InStrRev(nombre, ".")
    If p > 0 And p > InStrRev(nombre, "\") Then Extension = LCase$(Mid$(nombre, p + 1))
End Function

Private Function EsImagen(ByVal nombre As String) As Boolean
    Dim e As String
    e = Extension(nombre)
    If Len(e) > 0 Then EsImagen = (InStr(EXT_IMG, " " & e & " ") > 0)
End Function

Private Function NombreArchivo(ByVal ruta As String) As String
    NombreArchivo = Mid$(ruta, InStrRev(ruta, "\") + 1)
End Function

Private Function NombreSinExtension(ByVal nombre As String) As String
    Dim p As Long
    p = InStrRev(nombre, ".")
    If p > 1 Then NombreSinExtension = Left$(nombre, p - 1) Else NombreSinExtension = nombre
End Function

Private Function Numero(ByVal v As Variant) As Double   ' acepta "1,5" y "1.5"
    Numero = Val(Replace(Trim$(CStr(v)), ",", "."))
End Function

Private Sub GuardarConfig(frm As Object)
    On Error Resume Next
    If Len(mCarpeta) > 0 Then SaveSetting APP_REG, SEC_REG, "Carpeta", mCarpeta
    SaveSetting APP_REG, SEC_REG, "Modo", CStr(frm.cboTamano.ListIndex)
    SaveSetting APP_REG, SEC_REG, "Medida", CStr(frm.txtMedida.Value)
    SaveSetting APP_REG, SEC_REG, "Margen", CStr(frm.txtMargen.Value)
    SaveSetting APP_REG, SEC_REG, "Subcarpetas", IIf(CBool(frm.chkSubcarpetas.Value), "1", "0")
    SaveSetting APP_REG, SEC_REG, "Vista", IIf(CBool(frm.chkVista.Value), "1", "0")
    SaveSetting APP_REG, SEC_REG, "Bajar", IIf(CBool(frm.chkBajar.Value), "1", "0")
    SaveSetting APP_REG, SEC_REG, "Reemplazar", IIf(CBool(frm.chkReemplazar.Value), "1", "0")
    SaveSetting APP_REG, SEC_REG, "Filas", IIf(CBool(frm.chkFilas.Value), "1", "0")
    SaveSetting APP_REG, SEC_REG, "AutoCAD", IIf(CBool(frm.chkAutoCAD.Value), "1", "0")
End Sub

Private Function LeerNum(clave As String, defecto As Long, minV As Long, maxV As Long) As Long
    Dim v As Long
    v = CLng(Val(GetSetting(APP_REG, SEC_REG, clave, CStr(defecto))))
    If v < minV Or v > maxV Then v = defecto
    LeerNum = v
End Function

Private Function MinD(a As Double, b As Double) As Double
    If a < b Then MinD = a Else MinD = b
End Function

Private Function MaxD(a As Double, b As Double) As Double
    If a > b Then MaxD = a Else MaxD = b
End Function
