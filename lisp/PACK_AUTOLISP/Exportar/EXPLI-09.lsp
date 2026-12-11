(if (not LOTE:ssget) (defun LOTE:ssget (f) (if f (ssget f) (ssget))))

(defun c:EXPLI (/ 
                 ;; --- DECLARACIÓN ESTRICTA DE VARIABLES LOCALES ---
                 dwg_path csv_path f ss i ent ent_data obj_type obj_layer txt txt_raw
                 text_pgr val_ac val_ar val_am val_abase val_aasf val_actrans val_amc
                 ss_perf ss_desbr sum_perf str_perf sum_desbr str_desbr
                 obj len pt_flecha pt_texto dist_etiqueta ang_etiqueta unidad
                 fila prefijo linea_csv has_data delim get-numeric-val process-group
                 file_exists max_fila linea_actual pos1 pos2 temp id_str num_str
                 default_index fila_input res_perf res_desbr
                 toggle-color remove-spaces ent_pgr lst_texts_color extracted temp_val)

  ;; Cargar funciones de Visual LISP (ActiveX)
  (vl-load-com)

  ;; --- CONFIGURACIÓN DE PARÁMETROS FIJOS ---
  (setq dist_etiqueta 5.0) 
  (setq ang_etiqueta 45.0)  
  (setq unidad "m")
  (setq delim ";") ;; Separador de columnas CSV (punto y coma para Excel regional)
  
  (setq dwg_path (getvar "DWGPREFIX"))
  (setq csv_path (strcat dwg_path (vl-filename-base (getvar "DWGNAME")) "_Metrados_Secciones.csv"))

  ;; --- FUNCIÓN AUXILIAR: ELIMINAR ESPACIOS (Tolerancia a errores de tipeo) ---
  (defun remove-spaces (str / k res c)
    (setq res "")
    (setq k 1)
    (while (<= k (strlen str))
      (setq c (substr str k 1))
      (if (/= c " ") (setq res (strcat res c)))
      (setq k (1+ k))
    )
    res
  )

  ;; --- FUNCIÓN AUXILIAR: EXTRAER NÚMEROS DE TEXTOS ---
  (defun get-numeric-val (cadena clave / pos clave_eq temp_str pos_char)
    (setq clave_eq (strcat clave "="))
    (setq pos (vl-string-search (strcase clave_eq) (strcase cadena)))
    (if pos
      (progn
        (setq temp_str (substr cadena (+ 1 pos (strlen clave_eq))))
        (setq pos_char 1)
        (while (and (<= pos_char (strlen temp_str))
                    (wcmatch (substr temp_str pos_char 1) "#,."))
          (setq pos_char (1+ pos_char))
        )
        (substr temp_str 1 (1- pos_char))
      )
      ""
    )
  )

  ;; --- FUNCIÓN AUXILIAR: PROCESAR GRUPO DE POLILÍNEAS Y GESTIONAR CAPAS ---
  (defun process-group (ss_group prefijo_lbl / idx ent_grp obj_grp len_grp sum_grp str_grp txt_mleader source_layer mleader_obj)
    (setq sum_grp 0.0 str_grp "")
    (if (> (sslength ss_group) 0)
      (progn
        (setq idx 0)
        (repeat (sslength ss_group)
          (setq ent_grp (ssname ss_group idx))
          (setq obj_grp (vlax-ename->vla-object ent_grp))
          
          (setq source_layer (vla-get-Layer obj_grp))
          (setq len_grp (vlax-curve-getDistAtParam obj_grp (vlax-curve-getEndParam obj_grp)))
          (setq sum_grp (+ sum_grp len_grp))
          
          (if (= str_grp "")
            (setq str_grp (rtos len_grp 2 2))
            (setq str_grp (strcat str_grp "+" (rtos len_grp 2 2)))
          )

          ;; "_non" ignora los OSNAPs temporales al insertar etiquetas
          (setq txt_mleader (strcat prefijo_lbl ": " (rtos len_grp 2 2) unidad))
          (setq pt_flecha (vlax-curve-getPointAtDist obj_grp (/ len_grp 2.0)))
          (setq pt_texto (polar pt_flecha (* (/ ang_etiqueta 180.0) pi) dist_etiqueta))
          (command "_MLEADER" "_non" pt_flecha "_non" pt_texto txt_mleader)
          
          (setq mleader_obj (vlax-ename->vla-object (entlast)))
          (vla-put-Layer mleader_obj source_layer)
          
          (setq idx (1+ idx))
        )
      )
    )
    (list sum_grp str_grp)
  )

  ;; --- FUNCIÓN AUXILIAR: CAMBIAR COLOR (CONMUTADOR CIAN <-> MAGENTA) ---
  (defun toggle-color (entity / vla_obj col)
    (if entity
      (progn
        (setq vla_obj (vlax-ename->vla-object entity))
        (setq col (vla-get-color vla_obj))
        (cond
          ((= col 4) (vla-put-color vla_obj 6))
          ((= col 6) (vla-put-color vla_obj 4))
          (t (vla-put-color vla_obj 4))
        )
      )
    )
  )

  ;; --- INICIALIZACIÓN Y AUTO-NUMERACIÓN BASADA EN EL CSV ---
  (setq prefijo (getstring T "\nEscribe el prefijo para los lotes o presiona ENTER para usar 'L': "))
  (if (= prefijo "") (setq prefijo "L"))

  (setq file_exists (findfile csv_path))
  (setq max_fila 0)

  (if file_exists
    (progn
      (setq f (open csv_path "r"))
      (while (setq linea_actual (read-line f))
        (if (> (strlen linea_actual) 0)
          (progn
            (setq pos1 (vl-string-position (ascii delim) linea_actual))
            (if pos1
              (progn
                (setq temp (substr linea_actual (+ pos1 2)))
                (setq pos2 (vl-string-position (ascii delim) temp))
                (if pos2 (setq id_str (substr temp 1 pos2)) (setq id_str temp))
                
                (if (= (strcase (substr id_str 1 (strlen prefijo))) (strcase prefijo))
                  (progn
                    (setq num_str (substr id_str (1+ (strlen prefijo))))
                    (if (numberp (read num_str))
                      (if (> (atoi num_str) max_fila) (setq max_fila (atoi num_str)))
                    )
                  )
                )
              )
            )
          )
        )
      )
      (close f)
    )
  )

  (setq default_index (1+ max_fila))
  (setq fila_input (getint (strcat "\nIndice inicial del Lote '" prefijo "' <" (itoa default_index) ">: ")))
  (if fila_input (setq fila fila_input) (setq fila default_index))

  ;; --- GESTIÓN DE ENCABEZADOS DEL CSV ---
  (setq f (open csv_path "a"))
  (if f
    (progn
      (if (not file_exists)
        (write-line (strcat "Progresiva" delim "ID_Lote" delim "Suma_PERF" delim "Desglose_PERF" delim "Suma_DESBR" delim "Desglose_DESBR" delim "A.C." delim "A.R." delim "A.M." delim "A.Base" delim "A.Asf." delim "A.Cap.Trans." delim "A.M.C.") f)
      )
      (close f)
    )
    (progn
      (princ "\n¡ERROR CRÍTICO! El archivo CSV está abierto en Excel. Ciérralo para continuar.")
      (exit)
    )
  )

  (princ (strcat "\n--- INICIANDO EXTRACCIÓN | Lote inicial: " prefijo (itoa fila) " ---"))

  ;; --- BUCLE PRINCIPAL DE SELECCIÓN ---
  (while (progn 
           (princ (strcat "\n>>> Selecciona la sección (Lote " prefijo (itoa fila) ") (ENTER o ESC para salir): "))
           (setq ss (LOTE:ssget '((-4 . "<OR") (0 . "*POLYLINE,LINE,ARC") (0 . "*TEXT") (-4 . "OR>"))))
         )
    
    (setq i 0 text_pgr "" val_ac "" val_ar "" val_am "" val_abase "" val_aasf "" val_actrans "" val_amc "")
    (setq ss_perf (ssadd) ss_desbr (ssadd))
    (setq ent_pgr nil lst_texts_color nil)
    
    ;; 1. CLASIFICACIÓN DE OBJETOS
    (repeat (sslength ss)
      (setq ent (ssname ss i))
      (setq ent_data (entget ent))
      (setq obj_type (cdr (assoc 0 ent_data)))
      (setq obj_layer (strcase (cdr (assoc 8 ent_data))))
      
      (cond
        ;; Texto de Progresiva
        ((and (wcmatch obj_type "*TEXT") (= obj_layer "00-PGR"))
         (setq text_pgr (vla-get-TextString (vlax-ename->vla-object ent)))
         (setq ent_pgr ent)
        )
        
        ;; Textos de Áreas del Paquete Estructural (Capa R24)
        ((and (wcmatch obj_type "*TEXT") (= obj_layer "R24"))
         (setq txt_raw (vla-get-TextString (vlax-ename->vla-object ent)))
         (setq txt (remove-spaces txt_raw))
         (setq extracted nil)
         
         (setq temp_val (get-numeric-val txt "A.C.")) (if (= temp_val "") (setq temp_val (get-numeric-val txt "A.C")))
         (if (/= temp_val "") (progn (setq val_ac temp_val) (setq extracted T)))

         (setq temp_val (get-numeric-val txt "A.R.")) (if (= temp_val "") (setq temp_val (get-numeric-val txt "A.R")))
         (if (/= temp_val "") (progn (setq val_ar temp_val) (setq extracted T)))

         (setq temp_val (get-numeric-val txt "A.M.")) (if (= temp_val "") (setq temp_val (get-numeric-val txt "A.M")))
         (if (/= temp_val "") (progn (setq val_am temp_val) (setq extracted T)))

         (setq temp_val (get-numeric-val txt "A.Base.")) (if (= temp_val "") (setq temp_val (get-numeric-val txt "A.Base")))
         (if (/= temp_val "") (progn (setq val_abase temp_val) (setq extracted T)))

         (setq temp_val (get-numeric-val txt "A.Asf.")) (if (= temp_val "") (setq temp_val (get-numeric-val txt "A.Asf")))
         (if (/= temp_val "") (progn (setq val_aasf temp_val) (setq extracted T)))

         (setq temp_val (get-numeric-val txt "A.Cap.Trans.")) (if (= temp_val "") (setq temp_val (get-numeric-val txt "A.Cap.Trans")))
         (if (/= temp_val "") (progn (setq val_actrans temp_val) (setq extracted T)))
         
         (if extracted (setq lst_texts_color (cons ent lst_texts_color)))
        )
        
        ;; Textos de Áreas de Mejoramiento (Capa 00-MTR-MEJ-CORTE)
        ((and (wcmatch obj_type "*TEXT") (= obj_layer "00-MTR-MEJ-CORTE"))
         (setq txt_raw (vla-get-TextString (vlax-ename->vla-object ent)))
         (setq txt (remove-spaces txt_raw))
         (setq extracted nil)
         
         ;; Extracción exclusiva de A.M.C.
         (setq temp_val (get-numeric-val txt "A.M.C."))
         (if (= temp_val "") (setq temp_val (get-numeric-val txt "A.M.C")))
         (if (= temp_val "") (setq temp_val (get-numeric-val txt "AMC")))
         (if (/= temp_val "") (progn (setq val_amc temp_val) (setq extracted T)))
         
         (if extracted (setq lst_texts_color (cons ent lst_texts_color)))
        )
        
        ;; Geometrías
        ((and (wcmatch obj_type "*POLYLINE,LINE,ARC") (= obj_layer "00-MTR-PERF")) (ssadd ent ss_perf))
        ((and (wcmatch obj_type "*POLYLINE,LINE,ARC") (= obj_layer "00-MTR-DESBR")) (ssadd ent ss_desbr))
      )
      (setq i (1+ i))
    )
    
    ;; 2. PROCESAMIENTO GEOMÉTRICO
    (setq res_perf (process-group ss_perf (strcat prefijo (itoa fila) "-P")))
    (setq sum_perf (car res_perf) str_perf (cadr res_perf))
    
    (setq res_desbr (process-group ss_desbr (strcat prefijo (itoa fila) "-D")))
    (setq sum_desbr (car res_desbr) str_desbr (cadr res_desbr))

    ;; 3. VALIDACIÓN DE INGRESO Y ESCRITURA EN CSV
    (setq has_data (or (/= text_pgr "") (> sum_perf 0) (> sum_desbr 0) 
                       (/= val_ac "") (/= val_ar "") (/= val_am "") (/= val_abase "") (/= val_aasf "") (/= val_actrans "") (/= val_amc "")))
    
    (if has_data
      (progn
        (setq linea_csv (strcat 
                          text_pgr delim prefijo (itoa fila) delim
                          (if (> sum_perf 0) (rtos sum_perf 2 2) "") delim str_perf delim
                          (if (> sum_desbr 0) (rtos sum_desbr 2 2) "") delim str_desbr delim
                          val_ac delim val_ar delim val_am delim val_abase delim val_aasf delim val_actrans delim val_amc
                        ))
        
        (setq f (open csv_path "a"))
        (if f 
          (progn
            (write-line linea_csv f)
            (close f)
            
            ;; 4. RETROALIMENTACIÓN VISUAL (Unificada para ambas capas)
            (if ent_pgr (toggle-color ent_pgr))
            (foreach txt_ent lst_texts_color
              (toggle-color txt_ent)
            )
            
            (princ (strcat "\nLote " prefijo (itoa fila) " (" text_pgr ") guardado y verificado."))
          )
          (princ "\n¡ERROR! El CSV fue bloqueado externamente. Cierra Excel.")
        )
        (setq fila (1+ fila))
      )
      (princ "\nSelección vacía o sin capas requeridas. Se omitió.")
    )
  )
  (princ "\nProceso terminado exitosamente.")
  (princ)
)