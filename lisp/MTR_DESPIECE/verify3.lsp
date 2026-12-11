(defun vr (l) (apply 'strcat (mapcar '(lambda (x) (strcat (rtos x 2 3) ",")) l)))
(defun vpr (e p / v) (if (vlax-property-available-p e p) (progn (setq v (vl-catch-all-apply 'vlax-get-property (list e p))) (cond ((vl-catch-all-error-p v) "") ((= (type v) 'variant) (if (> (vlax-variant-type v) 8192) (vr (vlax-safearray->list (vlax-variant-value v))) (vl-princ-to-string (vlax-variant-value v)))) ((= (type v) 'REAL) (rtos v 2 4)) (T (vl-princ-to-string v)))) ""))
(defun vfp (e / on mn mx)
 (setq on (vla-get-ObjectName e))
 (if (wcmatch on "AcDbOle2Frame,AcDbViewport,AcDbRasterImage,AcDbWipeout") (strcat on "|" (vla-get-Layer e))
 (strcat on "|" (vla-get-Layer e) "|" (itoa (vla-get-Color e)) "|"
  (cond ((vlax-property-available-p e 'InsertionPoint) (vpr e 'InsertionPoint))
        ((vlax-property-available-p e 'Coordinates) (vpr e 'Coordinates))
        ((vlax-property-available-p e 'StartPoint) (strcat (vpr e 'StartPoint) (vpr e 'EndPoint)))
        ((vlax-property-available-p e 'Center) (vpr e 'Center))
        ((not (vl-catch-all-error-p (vl-catch-all-apply 'vla-GetBoundingBox (list e 'mn 'mx)))) (vr (append (vlax-safearray->list mn) (vlax-safearray->list mx))))
        (T ""))
  "|" (vpr e 'TextString) (vpr e 'Length) (vpr e 'Measurement) (vpr e 'Radius) (vpr e 'Name) (vpr e 'Rotation))))(defun vcmp (fo fc / a b n nd nm h o2 res)
 (setq a (vla-GetInterfaceObject (vlax-get-acad-object) "ObjectDBX.AxDbDocument.26"))
 (vla-Open a fo :vlax-true)
 (setq b nil) (vlax-for d (vla-get-Documents (vlax-get-acad-object)) (if (= (strcase (vla-get-FullName d)) (strcase fc)) (setq b d)))
 (if (not b) (progn (setq b (vla-GetInterfaceObject (vlax-get-acad-object) "ObjectDBX.AxDbDocument.26")) (vla-Open b fc :vlax-true)))
 (setq n 0 nd 0 nm 0 res nil)
 (vlax-for blk (vla-get-Blocks a)
  (if (= (vla-get-IsLayout blk) :vlax-true)
   (vlax-for e blk
    (setq n (1+ n) h (vla-get-Handle e))
    (setq o2 (vl-catch-all-apply 'vla-HandleToObject (list b h)))
    (cond ((vl-catch-all-error-p o2) (setq nm (1+ nm)) (if (< (length res) 15) (setq res (cons (list "MISSING" h (vfp e)) res))))
          ((/= (vfp e) (vfp o2)) (setq nd (1+ nd)) (if (not (wcmatch (vfp o2) "*-Model*")) (setq res (cons (list h (vfp e) (vfp o2)) res))))))))
 (vlax-release-object a) (if (= (type b) (quote VLA-OBJECT)) (vl-catch-all-apply (quote vlax-release-object) (list b)))
 (list n nd nm (mapcar (quote (lambda (x / a b) (setq a (cadr x) b (caddr x)) (list (substr a 1 (vl-string-search "|" a)) (if (wcmatch a "*|`*U*") "anon" (if (= (substr a 1 (vl-string-search "|" (substr a 30))) (substr b 1 (vl-string-search "|" (substr b 30)))) "sameprefix" "other"))))) res)))




