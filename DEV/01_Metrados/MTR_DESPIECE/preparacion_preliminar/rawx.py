"""rawx.py: ramas de medida exacta de MULTILEADER y HATCH para el volcado ext (sin ZOOM). parche(texto)->texto"""
RAMA=r'''((and wo (= ty "HATCH")) (setq x0 1e30 y0 1e30 x1 -1e30 y1 -1e30 pl nil et 0 st nil go T) (foreach q d (setq c (car q)) (cond ((not go)) ((= c 91) (setq st T)) ((not st)) ((= c 75) (setq go nil)) ((= c 92) (setq pl (/= 0 (logand 2 (cdr q))) et 0)) ((and (= c 72) (not pl)) (setq et (cdr q))) ((and (= c 10) (or pl (= et 1) (= et 3) (= et 4))) (ap (cadr q) (caddr q))) ((and (= c 11) (= et 1)) (ap (cadr q) (caddr q))) ((/= et 2)) ((= c 10) (setq hc (cdr q))) ((= c 40) (setq hr (cdr q))) ((= c 50) (setq ha (cdr q))) ((= c 51) (setq hb (cdr q))) ((= c 73) (if (= 0 (cdr q)) (setq ha (- ha) hb (- hb))) (setq hi 0) (repeat 9 (setq hz (+ ha (* (- hb ha) (/ hi 8.0))) hi (1+ hi)) (ap (+ (car hc) (* hr (cos hz))) (+ (cadr hc) (* hr (sin hz)))))))) (if (< x0 1e29) (strcat (r5 x0) "," (r5 y0) "," (r5 x1) "," (r5 y1)) ""))
((and wo (= ty "MULTILEADER")) (setq x0 1e30 y0 1e30 x1 -1e30 y1 -1e30 tw 0.0 th 0.0 tp nil tj 1 k1 nil st nil) (foreach q d (setq c (car q)) (cond ((and (= c 10) (> (cadr q) 1e5) (> (caddr q) 1e6)) (ap (cadr q) (caddr q))) ((and (= c 12) (not tp) (> (cadr q) 1e5)) (setq tp (cdr q))) ((and (= c 41) (not k1)) (setq th (cdr q) k1 T)) ((and (= c 43) tp (not st)) (setq tw (cdr q) st T)) ((and (= c 171) tp (= tj 1)) (setq tj (cdr q))))) (if tp (progn (setq nl 1 s (cond ((cdr (assoc 304 d))) (""))) (while (setq p (vl-string-search "\\P" s)) (setq nl (1+ nl) s (substr s (+ p 3)))) (setq p (- (car tp) (cond ((= tj 2) (/ tw 2.0)) ((= tj 3) tw) (T 0.0)))) (ap p (+ (cadr tp) (* 0.2 th))) (ap (+ p tw) (- (cadr tp) (* 1.67 th nl))))) (if (< x0 1e29) (strcat (r5 x0) "," (r5 y0) "," (r5 x1) "," (r5 y1)) ""))
'''.replace('\n',' ')
AP='(defun ap (x y) (setq x0 (min x0 x) y0 (min y0 y) x1 (max x1 x) y1 (max y1 y))) '
def parche(t):
    a='(cond ((and wo (= ty "REGION"))'; assert t.count(a)==1
    t=t.replace(a,'(cond '+RAMA+'((and wo (= ty "REGION"))'); b='(progn (defun g (c d / v)'; assert t.count(b)==1
    # lineas largas: accoreconsole admite pocas letras por linea; partir en ") ("
    out=[]
    for l in t.replace(b,'(progn '+AP+'(defun g (c d / v)').split('\n'):
        while len(l)>900:
            i=l.rfind(') (',0,900); assert i>0; out.append(l[:i+1]); l=l[i+2:]
        out.append(l)
    return '\n'.join(out)
