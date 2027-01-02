"""Prueba completa de Civil3D-MCP en un dibujo NUEVO y vacío de Civil 3D.

Uso: abrir Civil 3D con una plantilla métrica y ejecutar  python tests/live_test.py [--port 7786]
Se niega a correr si el dibujo ya tiene objetos de Civil 3D o está guardado en disco.
"""
import argparse, functools, json, math, os, sys, tempfile, time, urllib.request

ap = argparse.ArgumentParser()
ap.add_argument("--port", type=int, default=7786)
ap.add_argument("--verbose", action="store_true")
opt = ap.parse_args()
URL = f"http://localhost:{opt.port}/mcp"
results = []
print = functools.partial(print, flush=True)


class ToolError(Exception):
    pass


def rpc(method, params):
    body = json.dumps({"jsonrpc": "2.0", "id": 1, "method": method, "params": params}).encode()
    req = urllib.request.Request(URL, body, {"Content-Type": "application/json", "Accept": "application/json, text/event-stream"})
    text = urllib.request.urlopen(req, timeout=300).read().decode("utf-8")
    if text.startswith("event:") or text.startswith("data:"):
        text = next(l[5:] for l in text.splitlines() if l.startswith("data:"))
    msg = json.loads(text)
    if "error" in msg:
        raise ToolError(msg["error"]["message"])
    return msg["result"]


def call(tool, **args):
    r = rpc("tools/call", {"name": tool, "arguments": args})
    text = r["content"][0]["text"]
    if r.get("isError"):
        raise ToolError(text)
    return json.loads(text)


def test(name):
    def deco(f):
        try:
            f()
            results.append((name, True, ""))
            print("ok   ", name)
        except Exception as e:
            results.append((name, False, str(e)))
            print("FALLA", name, "->", type(e).__name__, str(e)[:600])
    return deco


def near(a, b, tol, what=""):
    assert abs(a - b) <= tol, f"{what}: {a} en vez de {b}"


def fails(f, text=""):
    try:
        f()
    except ToolError as e:
        assert text.lower() in str(e).lower(), f"mensaje inesperado: {e}"
        return
    raise AssertionError("debía fallar")


if rpc("initialize", {"protocolVersion": "2025-03-26", "capabilities": {}, "clientInfo": {"name": "live_test", "version": "1"}})["serverInfo"]["name"] != "civil3d-mcp":
    sys.exit("El puerto no es de Civil3D-MCP.")
info = call("civil_info")
if os.path.isabs(info["drawing"]) or info["counts"]:
    sys.exit(f"Este dibujo no está vacío o está guardado ({info['drawing']}): abre uno nuevo.")

Z = lambda x, y: 100 + 0.02 * x + 0.01 * y  # terreno plano inclinado: todo se puede comprobar a mano


@test("tools/list tiene 39 herramientas con descripción")
def _():
    t = rpc("tools/list", {})["tools"]
    assert len(t) == 39 and all(x["description"] for x in t), len(t)


@test("puntos: crear, consultar, grupo")
def _():
    pts = [{"x": x, "y": y, "z": Z(x, y), "description": "TN"} for x in range(-100, 701, 50) for y in range(-200, 301, 50)]
    assert call("create_points", points=pts)["count"] == len(pts)
    assert call("query_points", description=["TN"], limit=5)["total"] == len(pts)
    assert call("create_point_group", name="TERRENO", include_descriptions="TN*")["points"] == len(pts)
    assert call("query_points", group="TERRENO", window=[-1, -1, 51, 51])["total"] == 4


@test("puntos: exportar e importar")
def _():
    fmt = next(f for f in call("import_export_points", action="formats")["formats"] if f.startswith("PNEZD") and "comma" in f.lower())
    f = os.path.join(tempfile.gettempdir(), "c3m_test_points.txt")
    if os.path.exists(f):
        os.remove(f)
    n = call("import_export_points", action="export", file=f, format=fmt, group="TERRENO")["exported"]
    assert n == 187 and sum(1 for l in open(f) if l.strip()) >= 187, n
    fails(lambda: call("import_export_points", action="export", file=f, format=fmt), "ya existe")
    os.remove(f)


@test("superficie: crear desde grupo y consultar")
def _():
    s = call("create_surface", name="TN", point_groups=["TERRENO"])
    q = call("query_surface", surface="TN", points=[[25, 25], [5000, 0]], line=[[0, 0], [100, 0]], polygon=[[0, 0], [100, 0], [100, 100], [0, 100]], datum=100)
    near(q["points"][0]["elevation"], Z(25, 25), 1e-6)
    assert q["points"][1]["elevation"] is None
    near(q["points"][0]["slope"], math.hypot(.02, .01), 1e-6)
    v = q["bounded_volumes"]
    near(max(v["cut"], v["fill"]), 15000, 1, "volumen")


@test("superficie: líneas de rotura, contorno, cota y subir")
def _():
    call("create_surface", name="S2", points=[[0, 0, 10], [100, 0, 10], [100, 100, 10], [0, 100, 10]])
    call("edit_surface", surface="S2", operations=[{"op": "add_breaklines", "points": [[20, 50, 12], [80, 50, 12]]},
                                                 {"op": "add_boundary", "points": [[5, 5], [95, 5], [95, 95], [5, 95]], "non_destructive": True}, {"op": "raise", "delta": 1}])
    q = call("query_surface", surface="S2", points=[[50, 50], [2, 2]])
    near(q["points"][0]["elevation"], 13, 1e-6)
    assert q["points"][1]["elevation"] is None
    call("edit_surface", surface="S2", operations=[{"op": "add_points", "points": [[50, 20, 11]]}, {"op": "set_elevation", "points": [[50, 20, 15]]}])
    near(call("query_surface", surface="S2", points=[[50, 20]])["points"][0]["elevation"], 15, 1e-6)


@test("superficie: extraer curvas y borde")
def _():
    assert call("extract_surface", surface="TN", what="contours", interval=5, layer="C3M-CURVAS")["count"] >= 3
    assert call("extract_surface", surface="TN", what="border")["count"] >= 1


@test("superficie de volumen")
def _():
    call("create_surface", name="PLANO", points=[[0, 0, Z(0, 0) + 1], [100, 0, Z(100, 0) + 1], [100, 100, Z(100, 100) + 1], [0, 100, Z(0, 100) + 1]])
    v = call("create_surface", name="VOL", type="volume", base="TN", comparison="PLANO")["volumes"]
    near(v["UnadjustedFillVolume"], 10000, 5, str(v))


@test("alineamiento por PI con curva simple y espirales")
def _():
    a = call("create_alignment", name="EJE", start_station="1+000", pis=[{"x": 0, "y": 0}, {"x": 250, "y": 0, "radius": 120},
             {"x": 400, "y": 150, "radius": 100, "spiral_in": 30, "spiral_out": 30}, {"x": 600, "y": 100}])
    near(a["start_station"], 1000, 1e-6)
    subs = [e for g in a["geometry"] for e in g["elements"]]
    assert sorted(round(e["radius"]) for e in subs if e["type"] == "Arc") == [100, 120], subs
    assert sum(e["type"] == "Spiral" for e in subs) == 2
    q = call("query_alignment", alignment="EJE", geometry=False, stations=["1+100"], offset=5, points=[[100, -5]])
    near(q["stations"][0]["x"], 100, 1e-6); near(q["stations"][0]["y"], -5, 1e-6)
    near(q["points"][0]["station"], 1100, 1e-6); near(q["points"][0]["offset"], 5, 1e-6)


@test("alineamiento: curva imposible no deja nada")
def _():
    n = call("list_objects", kind="alignment")["total"]
    fails(lambda: call("create_alignment", name="MALO", pis=[{"x": 0, "y": 0}, {"x": 10, "y": 0, "radius": 5000}, {"x": 10, "y": 10}]), "PI 1")
    assert call("list_objects", kind="alignment")["total"] == n


@test("alineamiento paralelo, velocidad y cambio de radio")
def _():
    call("create_alignment", name="EJE-D", parent="EJE", offset=10)
    a = call("edit_alignment", alignment="EJE", design_speeds=[{"station": "1+000", "speed": 50}])
    assert a["design_speeds"][0]["speed"] == 50
    arc = next(g for g in a["geometry"] if g["type"] == "Arc")
    a = call("edit_alignment", alignment="EJE", set_radius=[{"id": arc["id"], "radius": 130}])
    assert any(abs(e.get("radius", 0) - 130) < 1e-6 for g in a["geometry"] for e in g["elements"])


@test("perfil de terreno y rasante")
def _():
    p = call("create_profile", name="TN-EJE", alignment="EJE", surface="TN")
    al = call("query_alignment", alignment="EJE", geometry=False)
    end = al["end_station"]
    call("create_profile", name="RAS", alignment="EJE", pvis=[{"station": 1000, "elevation": 101}, {"station": 1250, "elevation": 107, "curve_length": 80}, {"station": end, "elevation": 111}])
    q = call("query_profile", profile="RAS", compare="TN-EJE", stations=["1+100"])
    near(q["stations"][0]["elevation"], 103.4, 1e-6); near(q["stations"][0]["compare_elevation"], 102, 1e-6); near(q["stations"][0]["difference"], 1.4, 1e-6)
    assert len(q["pvis"]) == 3 and abs(q["pvis"][1]["curve_length"] - 80) < 1e-6, q["pvis"]
    e = call("edit_profile", profile="RAS", move=[{"station": 1250, "elevation": 107.5}])
    near(e["pvis"][1]["elevation"], 107.5, 1e-6)


@test("vista de perfil")
def _():
    v = call("create_profile_view", name="VP", alignment="EJE", position=[0, 1000])
    assert v["elevations"][1] > v["elevations"][0]


@test("ensamblaje con subensamblajes")
def _():
    a = call("create_assembly", name="SEC", position=[-300, 0], subassemblies=[
        {"class": "Subassembly.BasicLane", "side": "Right", "parameters": {"Width": 3.5}, "name": "CARR-D"},
        {"class": "Subassembly.BasicLane", "side": "Left", "parameters": {"Width": 3.5}, "name": "CARR-I"},
        {"class": "Subassembly.BasicSideSlopeCutDitch", "side": "Right", "attach_to": 0, "attach_point": 1, "name": "TALUD-D"},
        {"class": "Subassembly.BasicSideSlopeCutDitch", "side": "Left", "attach_to": 1, "attach_point": 1, "name": "TALUD-I"}])
    subs = [s for g in a["groups"] for s in g["subassemblies"]]
    assert len(subs) == 4, a
    assert {s["side"] for s in subs} == {"Left", "Right"}


@test("corredor con objetivo y superficies")
def _():
    k = call("create_corridor", name="VIA", alignment="EJE", profile="RAS", assembly="SEC", frequency=20, target_surface="TN",
             surfaces=[{"name": "VIA-TOP", "link_codes": ["Top"]}, {"name": "VIA-DATUM", "link_codes": ["Datum"]}])
    assert k["baselines"][0]["regions"][0]["sections"] > 25, k
    assert [t for t in k["targets"] if t["type"] == "Surface" and t["objects"] == ["TN"]], k["targets"]
    q = call("query_corridor", corridor="VIA", stations=["1+100"], shape_volumes=True)
    s = q["sections"][0]
    etw = [p for p in s["points"] if "ETW" in p["codes"].split(",")]
    assert sorted(round(p["offset"], 3) for p in etw) == [-3.5, 3.5], s["points"]
    assert q["shape_volumes"], q
    assert all(x["triangles"] for x in k["surfaces"]), k["surfaces"]
    near(call("query_surface", surface="VIA-TOP", points=[[100, 1]])["points"][0]["elevation"], 103.58, 1e-3, "superficie del corredor")


@test("corredor: región nueva y consulta de borde")
def _():
    q = call("query_corridor", corridor="VIA", feature_code="ETW", limit=5)
    assert len(q["feature_lines"]) == 2
    k = call("edit_corridor", corridor="VIA", set_regions=[{"region": "RG-1", "start_station": "1+020"}])
    near(k["baselines"][0]["regions"][0]["start_station"], 1020, 1e-6)


@test("líneas de muestreo y secciones")
def _():
    g = call("create_sample_lines", alignment="EJE", group="SL", interval=20, start_station="1+040", end_station="1+140", left_width=25, right_width=25)
    assert g["created"] == 6 and g["sources"], g
    q = call("query_sections", group="SL", stations=["1+100"])
    src = {s["source"]: s for s in q["sample_lines"][0]["sections"]}
    tn = next(v for k, v in src.items() if k == "TN")
    near(min(p[0] for p in tn["points"]), -25, 1e-3); assert len(src) >= 3, list(src)


@test("volúmenes por secciones")
def _():
    v = call("section_volumes", group="SL", material_list="MOV", existing="TN", design="VIA-DATUM")
    mats = {m["name"]: m for m in v["materials"]}
    tot = mats["TOTAL Civil 3D (con factores y correcciones)"]
    assert mats["Relleno"]["total_volume"] > 100, mats
    near(mats["Relleno"]["total_volume"], tot["cumulative_fill"], 1, "relleno contra Civil 3D")
    near(mats["Corte"]["total_volume"], tot["cumulative_cut"], 1, "corte contra Civil 3D")
    pav = call("section_volumes", group="SL", material_list="PAV", structures=[{"corridor": "VIA", "shape_codes": ["Pave1"]}])["materials"][0]
    near(pav["total_volume"], 7 * 0.2 * 100, 1e-3, "pavimento de 7.00 x 0.20 en 100 m")
    assert call("section_volumes", group="SL", material_list="MOV")["materials"] == v["materials"]
    fails(lambda: call("section_volumes", group="SL", material_list="MOV", existing="TN", design="VIA-DATUM"), "Ya existe")


@test("vistas de sección")
def _():
    assert call("create_section_views", group="SL", position=[1500, 0], stations=["1+040", "1+060"])["count"] == 2
    assert call("create_section_views", group="SL", position=[1500, 500])["count"] == 6


@test("red de tuberías con cotas de fondo")
def _():
    lists = call("query_pipe_network", parts_list="*")["parts_lists"]
    pl = next(p for p in lists if "Storm" in p) if any("Storm" in p for p in lists) else lists[0]
    n = call("create_pipe_network", name="ALC", parts_list=pl, surface="TN", structures=[
        {"id": "B1", "x": 0, "y": -50, "rim": 100, "sump": 97}, {"id": "B2", "x": 60, "y": -50, "rim": 101, "sump": 96.5}],
        pipes=[{"from": "B1", "to": "B2", "start_invert": 97.5, "end_invert": 97.0}])
    assert len(n["created"]) == 3
    q = call("query_pipe_network", network="ALC")
    p = q["pipes"][0]
    near(p["start_invert"], 97.5, 1e-3, "invert"); near(p["end_invert"], 97.0, 1e-3, "invert")
    near(p["length_2d"], 60, 1e-3); assert p["from"] and p["to"]
    s = {round(x["x"]): x for x in q["structures"]}
    near(s[0]["rim"], 100, 1e-3, "tapa"); near(s[0]["sump"], 97, 1e-3, "fondo"); assert s[0]["pipes"]


@test("línea característica: crear, cotas de superficie, editar")
def _():
    f = call("create_feature_line", name="FL1", points=[[0, 100, 0], [50, 100, 0], [100, 150, 0]], surface="TN")
    near(f["points"][1][2], Z(50, 100), 1e-6)
    e = call("edit_feature_line", feature_line="FL1", elevations=[{"index": 0, "elevation": 110}], insert_elevation_points=[[25, 100, 108]])
    assert len(e["points"]) == 4
    near(e["points"][0][2], 110, 1e-6)
    r = call("edit_feature_line", feature_line="FL1", **{"raise": 1})
    near(r["points"][0][2], 111, 1e-6)


@test("etiquetas")
def _():
    assert call("create_labels", type="surface_elevation", target="TN", points=[[10, 10], [20, 20]])["count"] == 2
    assert call("create_labels", type="surface_slope", target="TN", points=[[30, 30]])["count"] == 1
    assert call("create_labels", type="station_offset", target="alignment:EJE", points=[[100, 10]])["count"] == 1
    assert call("create_labels", type="surface_contours", target="TN", line=[[0, 0], [600, 0]])["count"] == 1
    assert call("create_labels", type="profile_station_elevation", target="VP", values=[[1100, 103]])["count"] == 1


@test("estilos")
def _():
    c = call("list_styles")["categories"]
    assert "SurfaceStyles" in c and any(k.startswith("LabelStyles.") for k in c), list(c)[:20]
    assert call("list_styles", category="SurfaceStyles")["styles"]


@test("listar y leer cada tipo de objeto")
def _():
    for k, n in call("civil_info")["counts"].items():
        l = call("list_objects", kind=k, limit=20)
        assert l["total"] == n, (k, n, l["total"])
        for o in l["objects"]:
            call("get_object", target="handle:" + o["handle"])
    fails(lambda: call("api_call", steps=[{"open": "profile:RAS", "as": "p"}, {"on": "$p", "get": "IsEditable"}]), "bloqueada")


@test("cambiar propiedades y estilo")
def _():
    st = call("list_styles", category="AlignmentStyles")["styles"][-1]["name"]
    call("set_properties", targets=["alignment:EJE"], properties={"Description": "Prueba"}, style=st)
    p = call("get_object", target="alignment:EJE", properties=["Description", "StyleName"])["properties"]
    assert p == {"Description": "Prueba", "StyleName": st}, p


@test("api_search")
def _():
    assert any("AddFreeSCS" in m for m in call("api_search", query="AddFreeSCS")["members"])
    assert call("api_search", type="SpiralType")["values"]
    fails(lambda: call("api_search", type="System.Diagnostics.Process"))


@test("api_call: lectura, salidas ref, simulación y fallo sin cambios")
def _():
    r = call("api_call", steps=[{"open": "alignment:EJE", "as": "a"}, {"on": "$a", "call": "PointLocation", "args": [1100.0, 0.0]}, {"on": "$a", "get": "Length"}])
    near(r["results"][1]["out"]["easting"], 100, 1e-6)
    w = [{"open": "alignment:EJE", "write": True, "as": "a"}, {"on": "$a", "set": "Description", "value": "X"}]
    assert call("api_call", steps=w, dry_run=True)["changes_saved"] is False
    fails(lambda: call("api_call", steps=w + [{"on": "$a", "call": "NoExiste"}]), "Paso 2")
    assert call("get_object", target="alignment:EJE", properties=["Description"])["properties"]["Description"] == "Prueba"
    call("api_call", steps=[{"type": "Site", "call": "Create", "args": ["$civil", "SITIO"]}])
    assert "SITIO" in call("civil_info")["names"]["site"]
    fails(lambda: call("api_call", steps=[{"type": "System.IO.File", "call": "Exists", "args": ["C:/x"]}]))


@test("reconstruir")
def _():
    call("rebuild_objects")
    assert call("rebuild_objects", targets=["VIA"])["rebuilt"]


@test("borrar: vista previa y confirmación")
def _():
    r = call("delete_objects", targets=["surface:VOL"])
    assert "would_delete" in r and call("list_objects", kind="surface", filter=["VOL"])["total"] == 1
    call("delete_objects", targets=["surface:VOL", "point:1"], confirm=True)
    assert call("list_objects", kind="surface", filter=["VOL"])["total"] == 0


@test("accesos directos a datos: consulta")
def _():
    assert "working_folder" in call("data_shortcuts", action="info")


@test("errores claros")
def _():
    fails(lambda: call("get_object", target="NO-EXISTE"))
    fails(lambda: call("list_objects", kind="raro"))
    fails(lambda: call("create_surface", name="TN"), "ya existe")


@test("deshacer: una U quita solo la última herramienta")
def _():
    count = lambda: call("list_objects", kind="alignment")["total"]
    n = count()
    call("create_alignment", name="U1", pis=[{"x": 0, "y": 500}, {"x": 100, "y": 500}])
    call("create_alignment", name="U2", pis=[{"x": 0, "y": 600}, {"x": 100, "y": 600}])
    assert count() == n + 2
    call("run_civil_command", command="_.U")
    time.sleep(2)
    assert call("list_objects", kind="alignment", filter=["U*"])["objects"][0]["name"] == "U1" and count() == n + 1, count()


bad = [r for r in results if not r[1]]
print(f"\n{len(results) - len(bad)} de {len(results)} correctas")
sys.exit(1 if bad else 0)
