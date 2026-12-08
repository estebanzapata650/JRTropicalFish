using System.Globalization;
using JRTropicalFish.Application.Crm;
using JRTropicalFish.Domain.Exportaciones;

namespace JRTropicalFish.Application.Exportaciones;

/// <summary>
/// Cálculos de los documentos del embarque, con las mismas fórmulas del libro «Formatos Comerciales»
/// (hojas Preinvoice, Est. Freight Costs, Orden cargue, Lista Empaque, Factura, Credit Note y Balance).
/// Funciones puras: se prueban con los números reales del despacho 12186.
/// </summary>
public static class ReglasEmbarque
{
    /// <summary>Número de preinvoice como lo arma el Excel: año y día del año ("2026-240").</summary>
    public static string NumeroPreinvoice(DateOnly fecha) =>
        $"{fecha.Year}-{fecha.DayOfYear.ToString("000", CultureInfo.InvariantCulture)}";

    /// <summary>"2 (Expo) * 45": bolsas, primeras 4 letras del tipo de bolsa y peces por bolsa.</summary>
    public static string TextoEmpaque(int bolsas, string? tipoBolsa, int pecesPorBolsa)
    {
        var tipo = string.IsNullOrWhiteSpace(tipoBolsa) ? "" : $" ({(tipoBolsa.Length > 4 ? tipoBolsa[..4] : tipoBolsa).Trim()})";
        return $"{bolsas}{tipo} * {pecesPorBolsa}";
    }

    /// <summary>Heat packs: uno por piso de cada caja.</summary>
    public static int HeatPacks(IEnumerable<CajaCantidad> cajas, IReadOnlyDictionary<Guid, TipoCajaFila> tipos) =>
        cajas.Sum(c => tipos.TryGetValue(c.TipoCajaId, out var t) ? c.Cantidad * t.Pisos : c.Cantidad);

    /// <summary>
    /// Flete estimado (hoja Est. Freight Costs): kg por tipo de caja; cargo por peso a la tarifa del cliente
    /// más fuel y JP fee; VSC con su mínimo; DBC % sobre el cargo por peso; DF % sobre el due agent.
    /// </summary>
    public static CalculoFlete Flete(IEnumerable<CajaCantidad> cajas, IReadOnlyDictionary<Guid, TipoCajaFila> tipos, TarifasFleteInfo t)
    {
        var pesos = cajas
            .Where(c => c.Cantidad > 0 && tipos.ContainsKey(c.TipoCajaId))
            .Select(c => new PesoCajas(tipos[c.TipoCajaId].DescripcionFactura, c.Cantidad, tipos[c.TipoCajaId].KgPorCaja))
            .ToList();
        var kg = pesos.Sum(p => p.Kg);
        var tarifa = Dinero(kg * t.TarifaKgCliente);
        var fuel = Dinero(kg * t.FuelKg);
        var jp = Dinero(kg * t.JpFeeKg);
        var cargoPeso = tarifa + fuel + jp;
        var vsc = ConMinimo(kg * t.VscKg, t.VscMinimo);
        var dbc = ConMinimo(cargoPeso * t.DbcPorcentaje / 100m, t.DbcMinimo);
        var df = ConMinimo(t.DueAgentCliente * t.DfPorcentaje / 100m, t.DfMinimo);
        var total = cargoPeso + vsc + dbc + df + t.DueAgentCliente + t.DueCarrier;
        return new CalculoFlete(pesos, kg, tarifa, fuel, jp, vsc, dbc, df, t.DueAgentCliente, t.DueCarrier, Dinero(total));
    }

    /// <summary>
    /// Preinvoice: peces × precio, descuento, cajas estimadas, heat packs, certificados y cargos, y el AWB
    /// estimado. Anticipo: 50 % del valor de los peces y 100 % del AWB.
    /// </summary>
    public static CalculoPreinvoice Preinvoice(
        IReadOnlyList<EmbarqueLineaFila> lineas,
        decimal descuentoPorcentaje,
        IReadOnlyList<CajaCantidad> cajas,
        IReadOnlyDictionary<Guid, TipoCajaFila> tipos,
        IReadOnlyList<CargoEmbarque> cargos,
        decimal awbEstimado)
    {
        var subtotal = lineas.Sum(l => l.Total);
        var descuento = Dinero(subtotal * descuentoPorcentaje / 100m);
        var lineasCargo = CargosDeCajas(cajas, tipos, cargos);
        var total = subtotal - descuento + lineasCargo.Sum(c => c.Total) + awbEstimado;
        return new CalculoPreinvoice(
            lineas.Sum(l => l.Cantidad),
            subtotal,
            descuento,
            lineasCargo,
            awbEstimado,
            Dinero(total),
            lineas.Sum(l => l.FraccionCaja),
            Dinero(subtotal * 0.5m),
            awbEstimado);
    }

    /// <summary>
    /// Orden de cargue: cada especie ocupa su fracción de caja en el orden de la lista; el acumulado dice
    /// en qué cajas va ("13 - 14"). Sin fracción, la especie queda sin caja asignada.
    /// </summary>
    public static IReadOnlyList<FilaOrdenCargue> OrdenCargue(IReadOnlyList<EmbarqueLineaFila> lineas)
    {
        var filas = new List<FilaOrdenCargue>();
        var acumulado = 0m;
        foreach (var l in lineas.OrderBy(l => l.Orden))
        {
            var anterior = acumulado;
            acumulado += l.FraccionCaja;
            int? inicio = null, fin = null;
            if (l.FraccionCaja > 0)
            {
                inicio = (int)Math.Floor(anterior) + 1;
                fin = Math.Max(inicio.Value, (int)Math.Ceiling(acumulado));
            }

            var especie = PrimerNombre(l.NombreComun) ?? l.NombreCientifico;
            filas.Add(new FilaOrdenCargue(l.Orden, l.ProductoCodigo, especie, l.Cantidad, l.Empaque, l.Nota, l.FraccionCaja, acumulado, inicio, fin));
        }

        return filas;
    }

    /// <summary>
    /// Factura: por caja desde el empaque real (bolsas × peces × precio); descuento; cajas reales con su
    /// heat pack; certificados y cargos; y el AWB real (o el estimado mientras no se conozca).
    /// </summary>
    public static CalculoFactura Factura(
        IReadOnlyList<EmbarqueEmpaqueFila> empaque,
        decimal descuentoPorcentaje,
        IReadOnlyList<CajaCantidad> cajas,
        IReadOnlyDictionary<Guid, TipoCajaFila> tipos,
        IReadOnlyList<CargoEmbarque> cargos,
        decimal? awbReal,
        decimal awbEstimado)
    {
        var subtotal = empaque.Sum(e => e.Total);
        var descuento = Dinero(subtotal * descuentoPorcentaje / 100m);
        var lineasCargo = CargosDeCajas(cajas, tipos, cargos);
        var awb = awbReal ?? awbEstimado;
        var total = subtotal - descuento + lineasCargo.Sum(c => c.Total) + awb;
        var costoBolsas = empaque.Sum(e => (e.TipoBolsaCosto ?? 0) * e.Bolsas);
        var cajasEmpacadas = empaque.Select(e => e.NumeroCaja).Distinct().Count();
        return new CalculoFactura(
            empaque.Sum(e => e.Cantidad),
            cajas.Sum(c => c.Cantidad) is > 0 and var n ? n : cajasEmpacadas,
            subtotal,
            descuento,
            lineasCargo,
            awb,
            awbReal is null,
            Dinero(total),
            costoBolsas);
    }

    /// <summary>Nota crédito: muertos reportados (DOA + ADD + FINAL) por especie × precio, menos el descuento.</summary>
    /// <summary>
    /// Nota crédito: (DOA + ADD + FINAL) × precio por especie y precio, más los ajustes por reclamo (peces × diferencia de
    /// precio), menos el descuento de la factura sobre ese subtotal.
    /// </summary>
    public static CalculoNotaCredito NotaCredito(
        IReadOnlyList<EmbarqueEmpaqueFila> empaque, decimal descuentoPorcentaje, IReadOnlyList<EmbarqueReclamoFila>? reclamos = null)
    {
        var lineas = empaque
            .Where(e => e.Muertos > 0)
            .GroupBy(e => (e.ProductoCodigo, e.NombreCientifico, e.Precio))
            .Select(g => new LineaNotaCredito(
                g.Key.ProductoCodigo, g.Key.NombreCientifico, g.First().NombreFactura ?? PrimerNombre(g.First().NombreComun), g.Sum(e => e.Muertos), g.Key.Precio))
            .OrderBy(l => l.ProductoCodigo, StringComparer.Ordinal)
            .ToList();
        var ajustes = (reclamos ?? []).OrderBy(x => x.ProductoCodigo, StringComparer.Ordinal).ThenBy(x => x.CreadoEn).ToList();
        var subtotalDoa = lineas.Sum(l => l.Total);
        var subtotalReclamos = ajustes.Sum(x => x.Credito);
        var subtotal = subtotalDoa + subtotalReclamos;
        var descuento = Dinero(subtotal * descuentoPorcentaje / 100m);
        return new CalculoNotaCredito(
            lineas, lineas.Sum(l => l.Muertos), ajustes, subtotalDoa, subtotalReclamos, subtotal, descuento, subtotal - descuento);
    }

    /// <summary>
    /// Un ajuste por reclamo: especie y precio de la factura (una fila del empaque), motivo de la lista, precio acordado
    /// menor y peces que no superen lo enviado a ese precio menos los muertos y otros reclamos.
    /// </summary>
    public static string? ValidarReclamo(
        CrearReclamoRequest r,
        IReadOnlyList<EmbarqueEmpaqueFila> empaque,
        IReadOnlyList<EmbarqueReclamoFila> existentes,
        IReadOnlySet<Guid> motivos)
    {
        var filas = empaque.Where(e => e.ProductoId == r.ProductoId && e.Precio == r.PrecioFacturado).ToList();
        if (filas.Count == 0)
        {
            return "Elige una especie de la factura con el precio con que se facturó.";
        }

        if (!motivos.Contains(r.MotivoId))
        {
            return "Elige el motivo del reclamo.";
        }

        if (r.Peces <= 0)
        {
            return "Indica a cuántos peces aplica el nuevo precio.";
        }

        if (r.PrecioNuevo < 0 || r.PrecioNuevo >= r.PrecioFacturado)
        {
            return "El precio acordado debe ser menor que el facturado y no negativo.";
        }

        if (r.Nota?.Trim().Length > 300)
        {
            return "La nota va hasta 300 caracteres.";
        }

        var libres = filas.Sum(f => f.Cantidad - f.Muertos)
            - existentes.Where(x => x.ProductoId == r.ProductoId && x.PrecioFacturado == r.PrecioFacturado).Sum(x => x.Peces);
        return r.Peces > libres
            ? $"{filas[0].ProductoCodigo}: a ese precio quedan {Math.Max(0, libres)} peces sin DOA ni otro reclamo."
            : null;
    }

    /// <summary>Que los muertos más los peces con reclamo no superen lo enviado de cada especie a cada precio.</summary>
    public static string? ValidarDoaConReclamos(
        IReadOnlyList<EmbarqueEmpaqueFila> empaque, IReadOnlyDictionary<Guid, int> muertosPorFila, IReadOnlyList<EmbarqueReclamoFila> reclamos)
    {
        foreach (var g in empaque.GroupBy(e => (e.ProductoId, e.Precio)))
        {
            var enviados = g.Sum(e => e.Cantidad);
            var muertos = g.Sum(e => muertosPorFila.GetValueOrDefault(e.Id, e.Muertos));
            var reclamados = reclamos.Where(x => x.ProductoId == g.Key.ProductoId && x.PrecioFacturado == g.Key.Precio).Sum(x => x.Peces);
            if (muertos + reclamados > enviados)
            {
                return $"{g.First().ProductoCodigo}: {muertos} muertos más {reclamados} peces con reclamo superan los {enviados} enviados.";
            }
        }

        return null;
    }

    public static CalculoBalance Balance(CalculoFactura factura, CalculoNotaCredito nota, PagoVentaResumen? pagos) =>
        new(factura.Total, nota.Total, pagos?.Pagado ?? 0, pagos?.CreditoRecibido ?? 0, pagos?.CreditoTrasladado ?? 0);

    /// <summary>Todos los cálculos del embarque de una vez (ficha y PDF usan los mismos números).</summary>
    public static CalculosEmbarque Calcular(
        EmbarqueFila e,
        TarifasFleteInfo tarifas,
        IReadOnlyList<CargoEmbarque> cargos,
        IReadOnlyList<CajaCantidad> estimadas,
        IReadOnlyList<CajaCantidad> reales,
        IReadOnlyList<EmbarqueLineaFila> lineas,
        IReadOnlyList<EmbarqueEmpaqueFila> empaque,
        IReadOnlyDictionary<Guid, TipoCajaFila> tipos,
        IReadOnlyList<EmbarqueReclamoFila>? reclamos = null,
        PagoVentaResumen? pagos = null)
    {
        var fleteEstimado = Flete(estimadas, tipos, tarifas);
        var preinvoice = Preinvoice(lineas, e.DescuentoPeces, estimadas, tipos, cargos, fleteEstimado.Total) with
        {
            CreditoAplicado = pagos?.CreditoRecibido ?? 0,
        };
        var cajasFactura = reales.Any(c => c.Cantidad > 0) ? reales : estimadas;
        var factura = Factura(empaque, e.DescuentoPeces, cajasFactura, tipos, cargos, e.AwbValor, Flete(cajasFactura, tipos, tarifas).Total);
        var nota = NotaCredito(empaque, e.DescuentoPeces, reclamos);
        return new CalculosEmbarque(preinvoice, fleteEstimado, OrdenCargue(lineas), factura, nota, Balance(factura, nota, pagos));
    }

    // --- Validaciones ---

    public static string? ValidarLineas(IReadOnlyList<LineaEmbarqueRequest> lineas) =>
        lineas.Count == 0 ? "Agrega al menos una especie."
        : lineas.Any(l => l.Cantidad <= 0) ? "Cada especie necesita una cantidad mayor a cero."
        : lineas.Any(l => l.Precio is < 0) ? "El precio no puede ser negativo."
        : lineas.Any(l => l.FraccionCaja is < 0 or > 50) ? "La fracción de caja va de 0 a 50."
        : lineas.GroupBy(l => l.ProductoId).Any(g => g.Count() > 1) ? "Una especie aparece dos veces: súmala en una sola línea."
        : null;

    public static string? ValidarEmpaque(IReadOnlyList<FilaEmpaqueRequest> filas) =>
        filas.Any(f => f.NumeroCaja <= 0 || f.NumeroCaja > 500) ? "El número de caja va de 1 a 500."
        : filas.Any(f => f.Bolsas <= 0) ? "Cada fila necesita al menos una bolsa."
        : filas.Any(f => f.PecesPorBolsa <= 0) ? "Indica cuántos peces van por bolsa."
        : filas.Any(f => f.Precio is < 0) ? "El precio no puede ser negativo."
        : null;

    public static string? ValidarCajas(IReadOnlyList<CajaCantidad> cajas, IReadOnlyDictionary<Guid, TipoCajaFila> tipos) =>
        cajas.Any(c => c.Cantidad < 0 || c.Cantidad > 500) ? "Las cajas van de 0 a 500."
        : cajas.Any(c => !tipos.ContainsKey(c.TipoCajaId)) ? "Hay un tipo de caja que no existe."
        : cajas.GroupBy(c => c.TipoCajaId).Any(g => g.Count() > 1) ? "Un tipo de caja aparece dos veces."
        : null;

    public static string? ValidarCargos(IReadOnlyList<CargoEmbarque> cargos) =>
        cargos.Any(c => !CodigosCargo.Todos.Contains(c.Codigo)) ? "Hay un cargo que no existe."
        : cargos.Any(c => c.Cantidad is < 0 or > 100 || c.Precio < 0) ? "Revisa las cantidades y precios de los cargos."
        : null;

    /// <summary>
    /// La preinvoice está aprobada desde que el cliente confirma: especies, cantidades, precios, lista y descuento quedan
    /// bloqueados. Lo que cambie en el despacho real (adiciones o faltantes) va en el empaque y sale en la factura.
    /// </summary>
    public static bool PreinvoiceAprobada(string estado) =>
        estado is EstadosEmbarque.Confirmado or EstadosEmbarque.Empacado or EstadosEmbarque.Facturado or EstadosEmbarque.Cerrado;

    /// <summary>Las adiciones van con la preinvoice aprobada y antes de facturar (confirmado o empacado).</summary>
    public static bool AdmiteAdiciones(string estado) => estado is EstadosEmbarque.Confirmado or EstadosEmbarque.Empacado;

    /// <summary>
    /// Líneas del pedido de cliente: la preinvoice más las adiciones, una por especie (la cantidad se suma). El precio es el
    /// de la preinvoice; una especie que solo llega por adición toma el de su primera adición. Orden: el de la preinvoice y
    /// después las especies nuevas en el orden en que se agregaron.
    /// </summary>
    public static IReadOnlyList<LineaCantidadPrecio> LineasConAdiciones(
        IEnumerable<LineaCantidadPrecio> preinvoice, IEnumerable<LineaCantidadPrecio> adiciones)
    {
        var resultado = new List<LineaCantidadPrecio>();
        foreach (var l in preinvoice.Concat(adiciones))
        {
            var i = resultado.FindIndex(x => x.ProductoId == l.ProductoId);
            if (i < 0)
            {
                resultado.Add(l);
            }
            else
            {
                resultado[i] = resultado[i] with { Cantidad = resultado[i].Cantidad + l.Cantidad };
            }
        }

        return resultado;
    }

    /// <summary>Volver a un paso anterior es reabrir: confirmado → preinvoice, empacado → confirmado, preinvoice → borrador.</summary>
    public static bool EsReapertura(string actual, string nuevo) => (actual, nuevo) is
        (EstadosEmbarque.Confirmado, EstadosEmbarque.PreinvoiceEnviada)
        or (EstadosEmbarque.Empacado, EstadosEmbarque.Confirmado)
        or (EstadosEmbarque.PreinvoiceEnviada, EstadosEmbarque.Borrador);

    /// <summary>Transiciones manuales. Facturado y cerrado los pone el sistema (emitir factura / nota crédito).</summary>
    public static bool TransicionManualValida(string actual, string nuevo) => (actual, nuevo) switch
    {
        (EstadosEmbarque.Borrador, EstadosEmbarque.PreinvoiceEnviada) => true,
        (EstadosEmbarque.PreinvoiceEnviada, EstadosEmbarque.Confirmado) => true,
        (EstadosEmbarque.PreinvoiceEnviada, EstadosEmbarque.Borrador) => true,
        (EstadosEmbarque.Confirmado, EstadosEmbarque.Empacado) => true,
        (EstadosEmbarque.Confirmado, EstadosEmbarque.PreinvoiceEnviada) => true,
        (EstadosEmbarque.Empacado, EstadosEmbarque.Confirmado) => true,
        (EstadosEmbarque.Facturado, EstadosEmbarque.Cerrado) => true,
        (_, EstadosEmbarque.Cancelado) => EstadosEmbarque.Editables.Contains(actual),
        _ => false,
    };

    // --- Auxiliares ---

    /// <summary>Cajas (por tipo), heat packs y los cargos con cantidad (certificados, airport fee…).</summary>
    private static List<LineaCargo> CargosDeCajas(
        IReadOnlyList<CajaCantidad> cajas, IReadOnlyDictionary<Guid, TipoCajaFila> tipos, IReadOnlyList<CargoEmbarque> cargos)
    {
        var lineas = new List<LineaCargo>();
        foreach (var c in cajas.Where(c => c.Cantidad > 0 && tipos.ContainsKey(c.TipoCajaId)))
        {
            lineas.Add(new LineaCargo(tipos[c.TipoCajaId].DescripcionFactura, c.Cantidad, tipos[c.TipoCajaId].PrecioUsd));
        }

        var heat = cargos.FirstOrDefault(c => c.Codigo == CodigosCargo.HeatPack);
        var heatPacks = HeatPacks(cajas, tipos);
        if (heat is not null && heatPacks > 0)
        {
            lineas.Add(new LineaCargo(heat.Nombre, heatPacks, heat.Precio));
        }

        lineas.AddRange(cargos.Where(c => c.Codigo != CodigosCargo.HeatPack && c.Cantidad > 0).Select(c => new LineaCargo(c.Nombre, c.Cantidad, c.Precio)));
        return lineas;
    }

    /// <summary>Si hay mínimo (> 0), se cobra el mayor entre el cálculo y el mínimo — salvo que el cálculo sea 0.</summary>
    private static decimal ConMinimo(decimal calculado, decimal minimo) =>
        Dinero(calculado <= 0 ? 0 : minimo > 0 ? Math.Max(calculado, minimo) : calculado);

    private static decimal Dinero(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    /// <summary>Primer nombre común ("Dainty Cory | Salt and Pepper Cory" → "Dainty Cory").</summary>
    public static string? PrimerNombre(string? nombres) =>
        string.IsNullOrWhiteSpace(nombres) ? null : nombres.Split('|')[0].Trim();

    // --- Orden de cargue (manual) ---

    /// <summary>
    /// Orden de cargue: una fila por especie del pedido (preinvoice + adiciones, sumadas) con lo que bodega guardó. Lo
    /// guardado va primero en su orden; lo que bodega aún no tocó sigue en el orden de la preinvoice, con la fracción de caja
    /// y la nota de la preinvoice y la bolsa del estándar de empaque como punto de partida. Los acuarios salen de las
    /// reservas de despacho del pedido. Lo guardado de una especie que ya no está en el pedido no sale.
    /// </summary>
    public static IReadOnlyList<FilaCargue> OrdenCargueManual(
        IReadOnlyList<EmbarqueLineaFila> preinvoice,
        IReadOnlyList<EmbarqueAdicionFila> adiciones,
        IReadOnlyList<EmbarqueCargueFila> guardadas,
        IReadOnlyList<ReservaCargue>? reservas = null,
        IReadOnlyList<BolsaEstandarFila>? estandares = null)
    {
        var especies = new List<(Guid Id, string Codigo, string Especie, string Cientifico, string? Talla)>();
        var cantidades = new Dictionary<Guid, (int Preinvoice, int Adicion)>();
        var lineas = preinvoice.OrderBy(l => l.Orden).ToDictionary(l => l.ProductoId);
        foreach (var l in preinvoice.OrderBy(l => l.Orden))
        {
            especies.Add((l.ProductoId, l.ProductoCodigo, PrimerNombre(l.NombreComun) ?? l.NombreCientifico, l.NombreCientifico, l.Talla));
            cantidades[l.ProductoId] = (l.Cantidad, 0);
        }

        foreach (var a in adiciones)
        {
            if (!cantidades.TryGetValue(a.ProductoId, out var c))
            {
                especies.Add((a.ProductoId, a.ProductoCodigo, PrimerNombre(a.NombreComun) ?? a.NombreCientifico, a.NombreCientifico, a.Talla));
                c = (0, 0);
            }

            cantidades[a.ProductoId] = (c.Preinvoice, c.Adicion + a.Cantidad);
        }

        var guardado = guardadas.ToDictionary(g => g.ProductoId);
        var bolsa = (estandares ?? []).GroupBy(b => b.ProductoId).ToDictionary(g => g.Key, g => g.First());
        var reservado = (reservas ?? []).GroupBy(r => r.ProductoId).ToDictionary(
            g => g.Key,
            g => (Total: g.Sum(r => r.Cantidad), Texto: string.Join(" · ", g.OrderBy(r => r.AcuarioCodigo, StringComparer.Ordinal)
                .GroupBy(r => r.AcuarioCodigo).Select(a => $"{a.Key}: {a.Sum(r => r.Cantidad)}"))));
        return especies
            .Select((e, i) => (e, Posicion: guardado.TryGetValue(e.Id, out var g) ? g.Orden : int.MaxValue, Indice: i))
            .OrderBy(x => x.Posicion).ThenBy(x => x.Indice)
            .Select(x =>
            {
                var (preinv, adicion) = cantidades[x.e.Id];
                var (total, texto) = reservado.TryGetValue(x.e.Id, out var r) ? r : (0, null);
                if (guardado.TryGetValue(x.e.Id, out var g))
                {
                    return new FilaCargue(x.e.Id, x.e.Codigo, x.e.Especie, x.e.Cientifico, x.e.Talla, preinv, adicion,
                        g.Caja, g.Cajas, g.TipoBolsaId, g.TipoBolsa, g.CantidadBolsa, total, texto, g.Nota);
                }

                var linea = lineas.GetValueOrDefault(x.e.Id);
                var estandar = bolsa.GetValueOrDefault(x.e.Id);
                return new FilaCargue(x.e.Id, x.e.Codigo, x.e.Especie, x.e.Cientifico, x.e.Talla, preinv, adicion,
                    null, linea is { FraccionCaja: > 0 } ? linea.FraccionCaja : null, estandar?.TipoBolsaId, estandar?.TipoBolsa,
                    null, total, texto, linea?.Nota);
            })
            .ToList();
    }

    /// <summary>Lo que bodega manda: solo especies del pedido, sin repetir, bolsas existentes, textos cortos y cajas de 0 a 100.</summary>
    public static string? ValidarOrdenCargue(
        IReadOnlyList<LineaCargueRequest> filas, IReadOnlySet<Guid> delPedido, IReadOnlySet<Guid> tiposBolsa) =>
        filas.Any(f => !delPedido.Contains(f.ProductoId)) ? "Hay una especie que no está en el pedido ni en las adiciones."
        : filas.GroupBy(f => f.ProductoId).Any(g => g.Count() > 1) ? "Una especie aparece dos veces en la orden de cargue."
        : filas.Any(f => f.TipoBolsaId is { } b && !tiposBolsa.Contains(b)) ? "El empaque elegido no existe o está inactivo."
        : filas.Any(f => f.Cajas is < 0 or > 100) ? "Las cajas de una especie van de 0 a 100."
        : filas.Any(f => f.Caja?.Trim().Length > 30) ? "La caja va hasta 30 caracteres (ej. «4 - 7»)."
        : filas.Any(f => f.CantidadBolsa?.Trim().Length > 50) ? "Los peces por bolsa van hasta 50 caracteres."
        : filas.Any(f => f.Nota?.Trim().Length > 300) ? "La nota va hasta 300 caracteres."
        : null;

    /// <summary>
    /// Estado de una especie para cargarla, en orden: reservada completa, reserva parcial, disponible (alcanza lo libre),
    /// en camino (hay pedido a proveedor pendiente), disponible insuficiente, por ubicar, no disponible (enferma o en
    /// tratamiento) y sin stock.
    /// </summary>
    public static string EstadoCargue(int cantidad, int reservado, int libre, int porUbicar, int noDisponible, int enCamino) =>
        cantidad > 0 && reservado >= cantidad ? EstadosCargue.Reservado
        : reservado > 0 ? EstadosCargue.Parcial
        : libre >= cantidad && libre > 0 ? EstadosCargue.Disponible
        : enCamino > 0 ? EstadosCargue.EnCamino
        : libre > 0 ? EstadosCargue.Disponible
        : porUbicar > 0 ? EstadosCargue.PorUbicar
        : noDisponible > 0 ? EstadosCargue.NoDisponible
        : EstadosCargue.SinStock;

    /// <summary>
    /// Disponibilidad de cada especie de la orden: sus acuarios (sano libre, enfermo, en tratamiento, por ubicar), lo
    /// reservado para este pedido, lo que viene de proveedores y el estado resultante.
    /// </summary>
    public static IReadOnlyList<DisponibilidadEspecieCargue> DisponibilidadCargue(
        IReadOnlyList<FilaCargue> filas, IReadOnlyList<AcuarioCargueFila> acuarios, IReadOnlyList<EnCaminoCargueFila> enCamino)
    {
        var porProducto = acuarios.GroupBy(a => a.ProductoId).ToDictionary(g => g.Key, g => g.ToList());
        var pedidos = enCamino.GroupBy(p => p.ProductoId).ToDictionary(g => g.Key, g => g.ToList());
        return filas.Select(f =>
        {
            var lista = porProducto.GetValueOrDefault(f.ProductoId) ?? [];
            var llegando = pedidos.GetValueOrDefault(f.ProductoId) ?? [];
            var reservado = lista.Sum(a => a.ReservadoEste);
            var libre = lista.Sum(a => Math.Max(0, a.Reservable - a.ReservadoEste));
            var porUbicar = lista.Where(a => a.AcuarioId is null && a.Condicion == "sano").Sum(a => a.Cantidad);
            var noDisponible = lista.Where(a => a.Condicion != "sano" || (a.AcuarioId is not null && a.Liberacion is not null)).Sum(a => a.Cantidad);
            var pendiente = llegando.Sum(p => p.Pendiente);
            return new DisponibilidadEspecieCargue(
                f.ProductoId, lista.FirstOrDefault()?.LineaId, f.Cantidad, reservado, libre, porUbicar, noDisponible, pendiente,
                EstadoCargue(f.Cantidad, reservado, libre, porUbicar, noDisponible, pendiente), lista, llegando);
        }).ToList();
    }
}

/// <summary>Estado de una especie en la orden de cargue (qué tan lista está para cargarse).</summary>
public static class EstadosCargue
{
    public const string Reservado = "reservado";
    public const string Parcial = "parcial";
    public const string Disponible = "disponible";
    public const string EnCamino = "en_camino";
    public const string PorUbicar = "por_ubicar";
    public const string NoDisponible = "no_disponible";
    public const string SinStock = "sin_stock";
}
