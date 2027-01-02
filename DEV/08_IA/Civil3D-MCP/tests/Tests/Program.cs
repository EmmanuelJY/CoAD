// Pruebas sin Civil 3D: lectura de progresivas e intervalos.
using System;
using System.Linq;
using Civil3DMcp;

int ok = 0, bad = 0;
void Check(string name, bool cond) { if (cond) ok++; else { bad++; Console.WriteLine("FALLA: " + name); } }
bool Throws(Action a) { try { a(); return false; } catch (ArgumentException) { return true; } }
bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;

Check("número", Near(Stations.Parse(1250.5), 1250.5));
Check("entero largo", Near(Stations.Parse(1250L), 1250));
Check("texto simple", Near(Stations.Parse("1250.5"), 1250.5));
Check("métrica", Near(Stations.Parse("1+250.50"), 1250.5));
Check("métrica con ceros", Near(Stations.Parse("0+005"), 5));
Check("imperial", Near(Stations.Parse("12+50.25"), 1250.25));
Check("negativa", Near(Stations.Parse("-0+020"), -20));
Check("texto no válido", Throws(() => Stations.Parse("abc")));
Check("vacía", Throws(() => Stations.Parse(null)));
Check("intervalo con resto", Stations.Range(0, 50, 20).SequenceEqual(new double[] { 0, 20, 40, 50 }));
Check("intervalo exacto", Stations.Range(0, 60, 20).SequenceEqual(new double[] { 0, 20, 40, 60 }));
Check("intervalo cero", Throws(() => Stations.Range(0, 60, 0)));
Check("intervalo al revés", Throws(() => Stations.Range(60, 0, 20)));
Check("demasiadas", Throws(() => Stations.Range(0, 1e6, 0.1)));
Console.WriteLine(ok + " correctas, " + bad + " con falla");
return bad == 0 ? 0 : 1;
