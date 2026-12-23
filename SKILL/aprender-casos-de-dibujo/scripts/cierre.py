"""Cierra subrasante, terreno y encauzamiento en los extremos de una seccion (familia cierre_secciones).

Coordenadas de la seccion: x horizontal, y cota. Las lineas son listas de (x, y).
`lado` es -1 para el extremo izquierdo y 1 para el derecho.
Los parametros salen de casos/cierre_secciones.json. Prueba: python3 cierre.py
"""
import json
import os

import numpy as np

RUTA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "casos", "cierre_secciones.json")


def parametros(ruta=RUTA):
    with open(ruta, encoding="utf-8") as f:
        return json.load(f)["parametros"]


def _orden(linea):
    p = np.array(linea, float)[:, :2]
    return p if p[0, 0] <= p[-1, 0] else p[::-1]


def _cota(linea, x):
    return float(np.interp(x, linea[:, 0], linea[:, 1]))


def _extremo(linea, lado):
    return (linea[0], linea[1]) if lado < 0 else (linea[-1], linea[-2])


def _ultimo_cruce(a, b, lado):
    dentro = b[(b[:, 0] >= a[0, 0]) & (b[:, 0] <= a[-1, 0]), 0]
    xs = sorted(set(a[:, 0]) | set(dentro))
    cruce = None
    for u, v in zip(xs, xs[1:]):
        du, dv = _cota(a, u) - _cota(b, u), _cota(a, v) - _cota(b, v)
        if du * dv < 0:
            x = u + (v - u) * du / (du - dv)
            if cruce is None or lado * x > lado * cruce:
                cruce = x
    return cruce


def cerrar_terreno(terreno, fin_estructura, fin_total, lado, par):
    """(caso, punto agregado o None). fin_estructura incluye el sobreancho; fin_total, el encauzamiento."""
    t = _orden(terreno)
    e, q = _extremo(t, lado)
    if lado * (fin_total - e[0]) <= par["contacto"]:
        return "T0", None
    if lado * (fin_estructura - e[0]) <= par["contacto"]:
        return "T3", None
    if e[1] > par["tope_ventana"]:
        return "T2", (float(fin_total), float(e[1]))
    m = (e[1] - q[1]) / (e[0] - q[0])
    return "T1", (float(fin_total), float(e[1] + m * (fin_total - e[0])))


def cerrar_subrasante(subrasante, terreno, lado, par):
    """(caso, tramo agregado, x hasta donde la subrasante limita el corte). Usar el terreno ya completo."""
    s, t = _orden(subrasante), _orden(terreno)
    e, q = _extremo(s, lado)
    if e[1] - _cota(t, e[0]) >= -par["contacto"]:
        return "S1", [], float(e[0])
    ancho, sube = lado * (e[0] - q[0]), e[1] - q[1]
    if sube < 0 and ancho > 1e-3 and -sube / ancho > par["pendiente_min_relleno"]:
        x = _ultimo_cruce(s, t, lado)
        if x is not None and lado * (e[0] - x) < par["avance_max"]:
            return "S2", [], float(x)
    if sube > 0 and sube > ancho:
        m = sube / ancho if ancho > 1e-3 else 1e6
        for k in np.arange(0, par["avance_max"], 0.002):
            x = e[0] + lado * k
            if e[1] + m * k >= _cota(t, x):
                return "S3", [tuple(map(float, e)), (float(x), _cota(t, x))], float(x)
    return "S4", [tuple(map(float, e)), (float(e[0]), _cota(t, e[0]))], float(e[0])


def cerrar_encauzamiento(encauzamiento, terreno, lado, par, lomo=None):
    """(caso, tramo agregado). Sin encauzamiento, `lomo` es la esquina exterior (x, y) del emboquillado."""
    t = _orden(terreno)
    if encauzamiento:
        e, q = _extremo(_orden(encauzamiento), lado)
    elif lomo is not None and t[0, 0] < lomo[0] < t[-1, 0]:
        e = np.array(lomo, float)
        q = e - [lado, 0]
    else:
        return "E0", []
    fin = t[0, 0] if lado < 0 else t[-1, 0]
    largo = lado * (fin - e[0])
    if largo <= par["contacto"] or _cota(t, e[0]) - e[1] <= par["contacto"]:
        return ("E1" if encauzamiento else "E0"), []
    m = (e[1] - q[1]) / max(abs(e[0] - q[0]), 1e-6)
    ks = np.r_[np.arange(0, largo, 0.002), largo]
    toca = [k for k in ks if e[1] + m * k >= _cota(t, e[0] + lado * k)]
    k = toca[0] if toca else largo
    return ("E2" if encauzamiento else "E3"), [tuple(map(float, e)), (float(e[0] + lado * k), float(e[1] + m * k))]


def _prueba():
    par = parametros()
    plano = [(-10, 5), (10, 5)]
    assert cerrar_subrasante([(-5, 4), (5, 4), (5.5, 5)], plano, 1, par)[0] == "S1"
    caso, _, x = cerrar_subrasante([(-5, 6), (5, 6), (8, 4)], plano, 1, par)
    assert caso == "S2" and abs(x - 6.5) < 1e-6
    caso, tramo, _ = cerrar_subrasante([(-5, 4), (5, 4), (5.25, 4.5)], plano, 1, par)
    assert caso == "S3" and abs(tramo[1][0] - 5.5) < 0.005
    caso, tramo, _ = cerrar_subrasante([(-5, 4), (5, 4)], plano, -1, par)
    assert caso == "S4" and tramo[1] == (-5.0, 5.0)
    assert cerrar_terreno([(-10, 5), (10, 7)], 12, 14, 1, par) == ("T1", (14.0, 7.4))
    assert cerrar_terreno([(-10, 5), (10, 15)], 12, 14, 1, par) == ("T2", (14.0, 15.0))
    assert cerrar_terreno(plano, 9, 14, 1, par) == ("T3", None)
    assert cerrar_encauzamiento([(6, 3), (8, 3)], plano, 1, par) == ("E2", [(8.0, 3.0), (10.0, 3.0)])
    assert cerrar_encauzamiento(None, plano, -1, par, (-7, 4)) == ("E3", [(-7.0, 4.0), (-10.0, 4.0)])
    print("cierre.py: 9 pruebas correctas")


if __name__ == "__main__":
    _prueba()
