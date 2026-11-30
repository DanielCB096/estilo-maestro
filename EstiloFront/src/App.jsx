import { useEffect, useMemo, useState } from 'react';

const money = (cents) =>
  (cents / 100).toLocaleString('es-MX', { style: 'currency', currency: 'MXN' });

const today = () => new Date().toLocaleDateString('en-CA');

const monday = () => {
  const d = new Date();
  const delta = (d.getDay() + 6) % 7;
  d.setDate(d.getDate() - delta);
  return d.toLocaleDateString('en-CA');
};

async function api(path, options = {}) {
  const { pin, headers, ...rest } = options;
  const response = await fetch('/api' + path, {
    headers: {
      'Content-Type': 'application/json',
      ...(pin ? { 'X-Pin': pin } : {}),
      ...headers,
    },
    ...rest,
  });
  if (!response.ok) {
    let message = 'No se pudo completar la operación.';
    try {
      const body = await response.json();
      if (body?.error) message = body.error;
    } catch {
      // Sin cuerpo JSON.
    }
    throw new Error(message);
  }
  if (response.status === 204) return null;
  return response.json();
}

async function fetchText(path) {
  const response = await fetch('/api' + path);
  if (!response.ok) {
    let message = 'No se pudo obtener el ticket.';
    try {
      const body = await response.json();
      if (body?.error) message = body.error;
    } catch {
      // Sin cuerpo JSON.
    }
    throw new Error(message);
  }
  return response.text();
}

const timeOf = (value) => (value ? value.slice(11, 16) : '');

export default function App() {
  const [tab, setTab] = useState('agenda');
  const [date, setDate] = useState(today());
  const [employees, setEmployees] = useState([]);
  const [services, setServices] = useState([]);
  const [products, setProducts] = useState([]);
  const [clients, setClients] = useState([]);
  const [appointments, setAppointments] = useState([]);
  const [dashboard, setDashboard] = useState(null);
  const [license, setLicense] = useState(null);
  const [settings, setSettings] = useState(null);
  const [ticket, setTicket] = useState(null);
  const [recoveryCode, setRecoveryCode] = useState('');
  const [prefill, setPrefill] = useState(null);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const report = (error) => {
    setError(error?.message ?? String(error));
    setNotice('');
  };

  const celebrate = (message) => {
    setNotice(message);
    setError('');
  };

  const loadCatalog = async () => {
    try {
      const [staff, catalog, shop, people] = await Promise.all([
        api('/employees'),
        api('/services'),
        api('/products'),
        api('/clients'),
      ]);
      setEmployees(staff);
      setServices(catalog);
      setProducts(shop);
      setClients(people);
    } catch (problem) {
      report(problem);
    }
  };

  const loadDay = async () => {
    try {
      const [board, agenda] = await Promise.all([
        api(`/dashboard?date=${date}`),
        api(`/appointments?date=${date}`),
      ]);
      setDashboard(board);
      setAppointments(agenda);
    } catch (problem) {
      report(problem);
    }
  };

  useEffect(() => {
    loadCatalog();
    api('/license').then(setLicense).catch(report);
    api('/settings').then(setSettings).catch(report);
  }, []);

  useEffect(() => {
    loadDay();
  }, [date]);

  const checkout = (appointment) => {
    setPrefill(appointment);
    setTab('cobrar');
  };

  const showTicket = async (saleId) => {
    try {
      setTicket({ text: await fetchText(`/sales/${saleId}/ticket`) });
    } catch (problem) {
      report(problem);
    }
  };

  const completeSetup = async (result) => {
    setSettings((current) => ({
      ...current,
      setupComplete: true,
      businessName: result.businessName,
      pinConfigured: true,
    }));
    await loadCatalog();
    if (result.recoveryCode) setRecoveryCode(result.recoveryCode);
    celebrate('Listo. Configuración guardada; ya puedes operar.');
  };

  const finishedSale = (sale) => {
    celebrate(`Venta ${sale.folio} por ${money(sale.totalCents)}.`);
    setPrefill(null);
    loadDay();
    loadCatalog();
    showTicket(sale.id);
  };

  return (
    <div className="app">
      <header className="top">
        <div>
          <h1>Estilo Maestro</h1>
          <p className="muted">Barbería y estética · operación local</p>
        </div>
        <div className="top-actions">
          <label className="date">
            <span>Día</span>
            <input type="date" value={date} onChange={(event) => setDate(event.target.value)} />
          </label>
          <LicenseBadge license={license} />
        </div>
      </header>

      <nav className="tabs">
        {[
          ['agenda', 'Agenda'],
          ['cobrar', 'Cobrar'],
          ['clientes', 'Clientes'],
          ['comisiones', 'Comisiones'],
          ['caja', 'Caja'],
          ['reportes', 'Reportes'],
          ['ajustes', 'Ajustes'],
        ].map(([id, label]) => (
          <button
            key={id}
            className={tab === id ? 'tab active' : 'tab'}
            onClick={() => setTab(id)}
          >
            {label}
          </button>
        ))}
      </nav>

      {error && <div className="alert error">{error}</div>}
      {notice && <div className="alert ok">{notice}</div>}

      {tab === 'agenda' && (
        <Agenda
          date={date}
          appointments={appointments}
          employees={employees}
          services={services}
          clients={clients}
          onReload={loadDay}
          onCheckout={checkout}
          onGoToSettings={() => setTab('ajustes')}
          onError={report}
        />
      )}

      {tab === 'cobrar' && (
        <Cobrar
          employees={employees}
          services={services}
          products={products}
          clients={clients}
          prefill={prefill}
          onDone={finishedSale}
          onGoToSettings={() => setTab('ajustes')}
          onError={report}
        />
      )}

      {tab === 'clientes' && (
        <Clientes clients={clients} onReload={loadCatalog} onError={report} onNotice={celebrate} />
      )}

      {tab === 'comisiones' && (
        <Comisiones settings={settings} onError={report} onNotice={celebrate} />
      )}

      {tab === 'caja' && (
        <Caja
          date={date}
          dashboard={dashboard}
          settings={settings}
          onReload={loadDay}
          onTicket={showTicket}
          onError={report}
          onNotice={celebrate}
        />
      )}

      {tab === 'reportes' && (
        <Reportes onError={report} />
      )}

      {tab === 'ajustes' && (
        <Ajustes
          license={license}
          setLicense={setLicense}
          settings={settings}
          setSettings={setSettings}
          employees={employees}
          services={services}
          products={products}
          onReload={loadCatalog}
          onError={report}
          onNotice={celebrate}
        />
      )}

      {settings && !settings.setupComplete && (
        <SetupModal settings={settings} onDone={completeSetup} onError={report} />
      )}

      <TicketModal ticket={ticket} onClose={() => setTicket(null)} />

      <RecoveryCodeModal code={recoveryCode} onClose={() => setRecoveryCode('')} />
    </div>
  );
}

function LicenseBadge({ license }) {
  if (!license) return <span className="badge gray">Licencia…</span>;
  const status = license.status;
  const tone = status.showWarning ? 'amber' : license.licenseFileExists ? 'green' : 'gray';
  return (
    <span className={`badge ${tone}`} title={status.detail}>
      {status.title}
    </span>
  );
}

function Agenda({ date, appointments, employees, services, clients, onReload, onCheckout, onGoToSettings, onError }) {
  const [cancelForm, setCancelForm] = useState(null);
  const [now, setNow] = useState(Date.now());
  const [notifyPermission, setNotifyPermission] = useState(
    typeof Notification !== 'undefined' ? Notification.permission : 'unsupported',
  );
  const [form, setForm] = useState({
    employeeId: '',
    clientId: '',
    clientName: '',
    clientPhone: '',
    serviceId: '',
    startsAt: `${date}T10:00`,
    notes: '',
  });

  useEffect(() => {
    setForm((current) => ({ ...current, startsAt: `${date}T10:00` }));
  }, [date]);

  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), 30000);
    return () => clearInterval(id);
  }, []);

  useEffect(() => {
    if (typeof Notification === 'undefined' || Notification.permission !== 'granted') return;

    const key = `estilo-avisos-${date}`;
    let sent = [];
    try { sent = JSON.parse(localStorage.getItem(key) || '[]'); } catch { sent = []; }
    const notified = new Set(sent);
    let changed = false;

    for (const appointment of appointments) {
      if (appointment.status !== 'pendiente') continue;
      const minutes = Math.round(
        (new Date(appointment.startsAt.replace(' ', 'T')).getTime() - now) / 60000,
      );
      if (minutes >= 0 && minutes <= 10 && !notified.has(appointment.id)) {
        new Notification('Turno próximo', {
          body: `${appointment.clientName} · ${appointment.serviceName} · ${timeOf(appointment.startsAt)}`,
        });
        notified.add(appointment.id);
        changed = true;
      }
    }

    if (changed) localStorage.setItem(key, JSON.stringify([...notified]));
  }, [appointments, now, date]);

  useEffect(() => {
    if (!form.employeeId && employees[0]) {
      setForm((current) => ({ ...current, employeeId: employees[0].id }));
    }
    if (!form.serviceId && services[0]) {
      setForm((current) => ({ ...current, serviceId: services[0].id }));
    }
  }, [employees, services]);

  const submit = async (event) => {
    event.preventDefault();
    try {
      await api('/appointments', {
        method: 'POST',
        body: JSON.stringify({
          employeeId: Number(form.employeeId),
          clientId: form.clientId ? Number(form.clientId) : null,
          clientName: form.clientName,
          clientPhone: form.clientPhone,
          serviceId: form.serviceId ? Number(form.serviceId) : null,
          startsAt: form.startsAt,
          notes: form.notes,
        }),
      });
      setForm((current) => ({ ...current, clientId: '', clientName: '', clientPhone: '', notes: '' }));
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const setStatus = async (id, status) => {
    try {
      await api(`/appointments/${id}/status`, {
        method: 'POST',
        body: JSON.stringify({ status }),
      });
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const cancel = async (event) => {
    event.preventDefault();
    try {
      await api(`/appointments/${cancelForm.appointment.id}/cancel`, {
        method: 'POST',
        body: JSON.stringify({
          reason: cancelForm.reason,
          cancelledBy: cancelForm.by,
        }),
      });
      setCancelForm(null);
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const activeEmployees = employees.filter((e) => e.active);
  const activeServices = services.filter((s) => s.active);
  const minutesUntil = (value) =>
    Math.round((new Date(value.replace(' ', 'T')).getTime() - now) / 60000);
  const nextAppointment = appointments
    .filter((appointment) => appointment.status === 'pendiente')
    .map((appointment) => ({ ...appointment, minutes: minutesUntil(appointment.startsAt) }))
    .filter((appointment) => appointment.minutes >= 0)
    .sort((a, b) => a.minutes - b.minutes)[0];

  const enableNotifications = async () => {
    if (typeof Notification === 'undefined') return;
    setNotifyPermission(await Notification.requestPermission());
  };

  return (
    <section className="grid two">
      {nextAppointment && (
        <div className={`panel reminder ${nextAppointment.minutes <= 15 ? 'soon' : ''}`}
          style={{ gridColumn: '1 / -1' }}>
          <div className="grow">
            <strong>
              Próximo turno
              {nextAppointment.minutes <= 15 && ` · en ${nextAppointment.minutes} min`}
            </strong>
            <p className="muted">
              {nextAppointment.clientName} · {nextAppointment.serviceName} ·{' '}
              {timeOf(nextAppointment.startsAt)}
            </p>
          </div>
          {notifyPermission === 'default' && (
            <button onClick={enableNotifications}>Activar avisos del navegador</button>
          )}
          {notifyPermission === 'granted' && <span className="badge green">Avisos activos</span>}
        </div>
      )}

      {activeServices.length === 0 && (
        <div className="panel empty" style={{ gridColumn: '1 / -1' }}>
          <h2>Aún no hay servicios</h2>
          <p className="muted">
            Agrega tu primer servicio (corte, barba, tinte) para poder registrar turnos.
          </p>
          <button className="primary" onClick={onGoToSettings}>Agregar servicio en Ajustes</button>
        </div>
      )}

      <div className="panel">
        <h2>Turnos del día</h2>
        {appointments.length === 0 && <p className="muted">Sin turnos para esta fecha.</p>}
        <div className="list">
          {appointments.map((appointment) => (
            <article key={appointment.id} className={`row status-${appointment.status}`}>
              <div className="when">
                <strong>{timeOf(appointment.startsAt)}</strong>
                <span>{appointment.status}</span>
              </div>
              <div className="grow">
                <strong>{appointment.clientName}</strong>
                <span>{appointment.serviceName || 'Sin servicio'} · {appointment.employeeName}</span>
                {appointment.notes && <small>{appointment.notes}</small>}
                {appointment.status === 'cancelado' && appointment.cancelReason && (
                  <small>Cancelado por {appointment.cancelledBy}: {appointment.cancelReason}</small>
                )}
              </div>
              <div className="actions">
                {appointment.status === 'pendiente' && (
                  <>
                    <button onClick={() => setStatus(appointment.id, 'atendido')}>Atendido</button>
                    <button className="primary" onClick={() => onCheckout(appointment)}>Cobrar</button>
                  </>
                )}
                {appointment.status === 'pendiente' && (
                  <button className="ghost" onClick={() => setCancelForm({
                    appointment,
                    reason: '',
                    by: employees.find((e) => e.active)?.name ?? 'Dueño',
                  })}>
                    Cancelar
                  </button>
                )}
              </div>
            </article>
          ))}
        </div>
      </div>

      <form className="panel" onSubmit={submit}>
        <h2>Nuevo turno</h2>
        <label>Cliente registrado (opcional)
          <select value={form.clientId} onChange={(e) => {
            const client = clients.find((c) => c.id === Number(e.target.value));
            setForm({
              ...form,
              clientId: e.target.value,
              clientName: client?.name ?? '',
              clientPhone: client?.phone ?? form.clientPhone,
            });
          }}>
            <option value="">Ocasional / nuevo</option>
            {clients.map((client) => (
              <option key={client.id} value={client.id}>{client.name} · {client.phone || 'sin teléfono'}</option>
            ))}
          </select>
        </label>
        <label>Cliente
          <input value={form.clientName} disabled={!!form.clientId}
            onChange={(e) => setForm({ ...form, clientName: e.target.value })} required />
        </label>
        <label>Teléfono
          <input value={form.clientPhone} disabled={!!form.clientId}
            onChange={(e) => setForm({ ...form, clientPhone: e.target.value })} />
        </label>
        <div className="two-fields">
          <label>Empleado
            <select value={form.employeeId} onChange={(e) => setForm({ ...form, employeeId: e.target.value })}>
              {activeEmployees.map((employee) => (
                <option key={employee.id} value={employee.id}>{employee.name}</option>
              ))}
            </select>
          </label>
          <label>Servicio
            <select value={form.serviceId} onChange={(e) => setForm({ ...form, serviceId: e.target.value })}>
              {activeServices.length === 0 && <option value="">Sin servicios</option>}
              {activeServices.map((service) => (
                <option key={service.id} value={service.id}>
                  {service.name} · {money(service.priceCents)}
                </option>
              ))}
            </select>
          </label>
        </div>
        <label>Inicio
          <input type="datetime-local" value={form.startsAt} onChange={(e) => setForm({ ...form, startsAt: e.target.value })} required />
        </label>
        <label>Notas
          <input value={form.notes} onChange={(e) => setForm({ ...form, notes: e.target.value })} />
        </label>
        <button className="primary" type="submit" disabled={activeServices.length === 0}>
          Guardar turno
        </button>
      </form>

      {cancelForm && (
        <div className="overlay" role="dialog" aria-modal="true">
          <form className="modal" onSubmit={cancel}>
            <div className="modal-head">
              <h2>Cancelar turno</h2>
              <button type="button" className="ghost" onClick={() => setCancelForm(null)}>Cerrar</button>
            </div>
            <p className="muted">
              {cancelForm.appointment.clientName} · {timeOf(cancelForm.appointment.startsAt)}
            </p>
            <label>Motivo
              <input value={cancelForm.reason}
                onChange={(e) => setCancelForm({ ...cancelForm, reason: e.target.value })} required />
            </label>
            <label>¿Quién cancela?
              <input value={cancelForm.by}
                onChange={(e) => setCancelForm({ ...cancelForm, by: e.target.value })} required />
            </label>
            <button className="primary" type="submit">Cancelar turno</button>
          </form>
        </div>
      )}
    </section>
  );
}

function Cobrar({ employees, services, products, clients, prefill, onDone, onGoToSettings, onError }) {
  const [employeeId, setEmployeeId] = useState('');
  const [clientId, setClientId] = useState('');
  const [clientName, setClientName] = useState('');
  const [discount, setDiscount] = useState('');
  const [tip, setTip] = useState('');
  const [paymentMethod, setPaymentMethod] = useState('efectivo');
  const [lines, setLines] = useState([]);
  const [appointmentId, setAppointmentId] = useState(null);

  useEffect(() => {
    if (prefill) {
      setEmployeeId(String(prefill.employeeId));
      setClientId(prefill.clientId ? String(prefill.clientId) : '');
      setClientName(prefill.clientName);
      setAppointmentId(prefill.id);
      if (prefill.serviceId) {
        const service = services.find((s) => s.id === prefill.serviceId);
        if (service) setLines([{ kind: 'servicio', referenceId: service.id, name: service.name, price: service.priceCents, quantity: 1 }]);
      }
    } else if (!employeeId && employees[0]) {
      setEmployeeId(String(employees[0].id));
    }
  }, [prefill, employees, services]);

  const subtotal = useMemo(
    () => lines.reduce((sum, line) => sum + line.price * line.quantity, 0),
    [lines],
  );
  const discountCents = Math.max(0, Math.round(Number(discount || 0) * 100));
  const tipCents = Math.max(0, Math.round(Number(tip || 0) * 100));
  const total = subtotal - discountCents + tipCents;
  const discountValid = discountCents <= subtotal;

  const addService = (id) => {
    const service = services.find((s) => s.id === Number(id));
    if (!service) return;
    setLines((current) => {
      if (current.some((line) => line.kind === 'servicio' && line.referenceId === service.id)) return current;
      return [...current, { kind: 'servicio', referenceId: service.id, name: service.name, price: service.priceCents, quantity: 1 }];
    });
  };

  const addProduct = (id) => {
    const product = products.find((p) => p.id === Number(id));
    if (!product) return;
    setLines((current) => {
      const existing = current.find((line) => line.kind === 'producto' && line.referenceId === product.id);
      if (existing) {
        if (existing.quantity >= product.stock) return current;
        return current.map((line) => line === existing ? { ...line, quantity: line.quantity + 1 } : line);
      }
      if (product.stock < 1) return current;
      return [...current, { kind: 'producto', referenceId: product.id, name: product.name, price: product.priceCents, quantity: 1 }];
    });
  };

  const changeQuantity = (index, delta) => {
    setLines((current) => current
      .map((line, position) => {
        if (position !== index) return line;
        if (line.kind === 'servicio') return line;
        const product = products.find((p) => p.id === line.referenceId);
        const next = line.quantity + delta;
        if (next < 1 || next > (product?.stock ?? 0)) return line;
        return { ...line, quantity: next };
      }));
  };

  const submit = async () => {
    try {
      const sale = await api('/sales', {
        method: 'POST',
        body: JSON.stringify({
          employeeId: Number(employeeId),
          clientId: clientId ? Number(clientId) : null,
          clientName,
          paymentMethod,
          appointmentId,
          discountCents,
          tipCents,
          lines: lines.map((line) => ({
            kind: line.kind,
            referenceId: line.referenceId,
            quantity: line.quantity,
          })),
        }),
      });
      setLines([]);
      setClientId('');
      setClientName('');
      setDiscount('');
      setTip('');
      setAppointmentId(null);
      onDone(sale);
    } catch (problem) {
      onError(problem);
    }
  };

  const activeServices = services.filter((s) => s.active);
  const activeProducts = products.filter((p) => p.active);

  return (
    <section className="grid two">
      <div className="panel">
        <h2>Carrito</h2>
        {lines.length === 0 && <p className="muted">Agrega servicios o productos.</p>}
        <div className="list">
          {lines.map((line, index) => (
            <article key={`${line.kind}-${line.referenceId}`} className="row">
              <div className="grow">
                <strong>{line.name}</strong>
                <span>{line.kind} · {money(line.price)}</span>
              </div>
              <div className="quantity">
                {line.kind === 'producto' && <button onClick={() => changeQuantity(index, -1)}>−</button>}
                <span>{line.quantity}</span>
                {line.kind === 'producto' && <button onClick={() => changeQuantity(index, 1)}>+</button>}
              </div>
              <strong>{money(line.price * line.quantity)}</strong>
              <button className="ghost" onClick={() => setLines(lines.filter((_, i) => i !== index))}>Quitar</button>
            </article>
          ))}
        </div>

        <div className="two-fields">
          <label>Descuento ($)
            <input type="number" min="0" step="0.01" value={discount}
              onChange={(e) => setDiscount(e.target.value)} placeholder="0.00" />
          </label>
          <label>Propina ($)
            <input type="number" min="0" step="0.01" value={tip}
              onChange={(e) => setTip(e.target.value)} placeholder="0.00" />
          </label>
        </div>
        <p className="muted small">
          Subtotal {money(subtotal)} · Descuento {money(discountCents)} · Propina {money(tipCents)}
        </p>
        {!discountValid && <p className="pending">El descuento supera el subtotal.</p>}
        <div className="total">
          <span>Total</span>
          <strong>{money(total)}</strong>
        </div>

        <div className="two-fields">
          <label>Empleado
            <select value={employeeId} onChange={(e) => setEmployeeId(e.target.value)}>
              {employees.filter((e) => e.active).map((employee) => (
                <option key={employee.id} value={employee.id}>{employee.name}</option>
              ))}
            </select>
          </label>
          <label>Método
            <select value={paymentMethod} onChange={(e) => setPaymentMethod(e.target.value)}>
              <option value="efectivo">Efectivo</option>
              <option value="tarjeta">Tarjeta</option>
              <option value="transferencia">Transferencia</option>
            </select>
          </label>
        </div>
        <label>Cliente registrado (opcional)
          <select value={clientId} onChange={(e) => {
            const client = clients.find((c) => c.id === Number(e.target.value));
            setClientId(e.target.value);
            setClientName(client?.name ?? '');
          }}>
            <option value="">Ocasional / nuevo</option>
            {clients.map((client) => (
              <option key={client.id} value={client.id}>{client.name} · {client.phone || 'sin teléfono'}</option>
            ))}
          </select>
        </label>
        <label>Cliente (opcional)
          <input value={clientName} disabled={!!clientId}
            onChange={(e) => setClientName(e.target.value)} />
        </label>
        <button className="primary" disabled={lines.length === 0 || !discountValid || total <= 0} onClick={submit}>
          Cobrar {money(total)}
        </button>
      </div>

      <div className="panel">
        <h2>Servicios</h2>
        {activeServices.length === 0 && (
          <>
            <p className="muted">No hay servicios activos.</p>
            <button onClick={onGoToSettings}>Agregar en Ajustes</button>
          </>
        )}
        <div className="chips">
          {activeServices.map((service) => (
            <button key={service.id} className="chip" onClick={() => addService(service.id)}>
              {service.name} · {money(service.priceCents)}
            </button>
          ))}
        </div>
        <h2>Productos</h2>
        {activeProducts.length === 0 && (
          <p className="muted">Sin productos de reventa.</p>
        )}
        <div className="chips">
          {activeProducts.map((product) => (
            <button key={product.id} className="chip" onClick={() => addProduct(product.id)} disabled={product.stock < 1}>
              {product.name} · {money(product.priceCents)} · {product.stock} en stock
            </button>
          ))}
        </div>
      </div>
    </section>
  );
}

function Clientes({ clients, onReload, onError, onNotice }) {
  const [search, setSearch] = useState('');
  const [form, setForm] = useState({ name: '', phone: '', notes: '' });
  const [history, setHistory] = useState(null);

  const fold = (value) => (value || '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase();

  const digits = (value) => (value || '').replace(/\D/g, '');

  const visible = clients.filter((client) =>
    fold(client.name).includes(fold(search)) ||
    (digits(search).length > 0 && digits(client.phone).includes(digits(search))));

  const add = async (event) => {
    event.preventDefault();
    try {
      await api('/clients', {
        method: 'POST',
        body: JSON.stringify(form),
      });
      setForm({ name: '', phone: '', notes: '' });
      onNotice('Cliente agregado.');
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const openHistory = async (id) => {
    try {
      setHistory(await api(`/clients/${id}`));
    } catch (problem) {
      onError(problem);
    }
  };

  return (
    <section className="grid two">
      <div className="panel">
        <h2>Clientes</h2>
        <div className="filters">
          <label>Buscar
            <input value={search} onChange={(e) => setSearch(e.target.value)}
              placeholder="Nombre o teléfono" />
          </label>
        </div>
        {visible.length === 0 && (
          <p className="muted">
            {clients.length === 0
              ? 'Todavía no hay clientes. Agrega el primero a la derecha.'
              : 'Sin coincidencias.'}
          </p>
        )}
        <div className="list">
          {visible.map((client) => (
            <article key={client.id} className="row">
              <div className="grow">
                <strong>{client.name}</strong>
                <span>{client.phone || 'Sin teléfono'} · {client.visits} visitas · {money(client.totalCents)}</span>
                {client.lastVisit && <small>Última: {client.lastVisit.slice(0, 10)}</small>}
              </div>
              <button onClick={() => openHistory(client.id)}>Historial</button>
            </article>
          ))}
        </div>
      </div>

      <form className="panel" onSubmit={add}>
        <h2>Nuevo cliente</h2>
        <label>Nombre
          <input value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} required />
        </label>
        <label>Teléfono
          <input value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} />
        </label>
        <label>Notas
          <input value={form.notes} onChange={(e) => setForm({ ...form, notes: e.target.value })}
            placeholder="Preferencias, alergias, horario" />
        </label>
        <button className="primary" type="submit">Guardar cliente</button>
      </form>

      {history && (
        <div className="overlay" role="dialog" aria-modal="true">
          <div className="modal wide">
            <div className="modal-head">
              <h2>{history.client.name}</h2>
              <button className="ghost" onClick={() => setHistory(null)}>Cerrar</button>
            </div>
            <p className="muted">
              {history.client.phone || 'Sin teléfono'} · {history.appointments} turnos ·{' '}
              {history.client.visits} visitas pagadas · {money(history.client.totalCents)}
            </p>
            {history.client.notes && <p className="muted">{history.client.notes}</p>}
            <table>
              <thead>
                <tr><th>Fecha</th><th>Folio</th><th>Método</th><th>Total</th></tr>
              </thead>
              <tbody>
                {history.sales.map((sale) => (
                  <tr key={sale.id}>
                    <td>{sale.createdAt.slice(0, 10)}</td>
                    <td>{sale.folio}</td>
                    <td>{sale.paymentMethod}</td>
                    <td>{money(sale.totalCents)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            {history.sales.length === 0 && <p className="muted">Sin ventas registradas.</p>}
          </div>
        </div>
      )}
    </section>
  );
}

function Comisiones({ settings, onError, onNotice }) {
  const [from, setFrom] = useState(monday());
  const [to, setTo] = useState(today());
  const [rows, setRows] = useState([]);
  const [pin, setPin] = useState('');

  const load = async () => {
    try {
      setRows(await api(`/commissions?from=${from}&to=${to}`));
    } catch (problem) {
      onError(problem);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const pay = async (employeeId) => {
    try {
      await api('/commissions/pay', {
        method: 'POST',
        pin,
        body: JSON.stringify({ employeeId, fromDate: from, toDate: to }),
      });
      onNotice('Comisión liquidada.');
      load();
    } catch (problem) {
      onError(problem);
    }
  };

  return (
    <section className="panel">
      <h2>Comisiones por empleado</h2>
      <div className="filters">
        <label>Desde <input type="date" value={from} onChange={(e) => setFrom(e.target.value)} /></label>
        <label>Hasta <input type="date" value={to} onChange={(e) => setTo(e.target.value)} /></label>
        <label>PIN de dueño
          <input type="password" inputMode="numeric" value={pin}
            onChange={(e) => setPin(e.target.value)} placeholder="Para liquidar" />
        </label>
        <button onClick={load}>Consultar</button>
      </div>
      {!settings?.pinConfigured && (
        <p className="pending">Configura un PIN en Ajustes para poder liquidar comisiones.</p>
      )}
      <table>
        <thead>
          <tr>
            <th>Empleado</th>
            <th>Servicios</th>
            <th>Vendido</th>
            <th>Comisión</th>
            <th>Pagado</th>
            <th>Pendiente</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.employeeId}>
              <td>{row.employeeName}</td>
              <td>{row.services}</td>
              <td>{money(row.salesCents)}</td>
              <td>{money(row.commissionCents)}</td>
              <td>{money(row.paidCents)}</td>
              <td className={row.pendingCents > 0 ? 'pending' : ''}>{money(row.pendingCents)}</td>
              <td>
                <button
                  disabled={row.pendingCents <= 0 || !settings?.pinConfigured || !pin}
                  onClick={() => pay(row.employeeId)}
                >
                  Liquidar
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      <p className="muted">La liquidación registra el pago del periodo consultado. No bloquea la operación.</p>
    </section>
  );
}

function Caja({ date, dashboard, settings, onReload, onTicket, onError, onNotice }) {
  const [summary, setSummary] = useState(null);
  const [movements, setMovements] = useState([]);
  const [closings, setClosings] = useState([]);
  const [sales, setSales] = useState([]);
  const [movement, setMovement] = useState({ kind: 'fondo', amount: '', reason: '' });
  const [close, setClose] = useState({ counted: '', notes: '', pin: '' });

  const load = async () => {
    try {
      const [cash, list, history, tickets] = await Promise.all([
        api(`/cash?date=${date}`),
        api(`/cash/movements?date=${date}`),
        api('/cash/closings?limit=10'),
        api(`/sales?date=${date}`),
      ]);
      setSummary(cash);
      setMovements(list);
      setClosings(history);
      setSales(tickets);
    } catch (problem) {
      onError(problem);
    }
  };

  useEffect(() => {
    load();
  }, [date]);

  const addMovement = async (event) => {
    event.preventDefault();
    try {
      await api('/cash/movements', {
        method: 'POST',
        body: JSON.stringify({
          kind: movement.kind,
          amountCents: Math.round(Number(movement.amount) * 100),
          reason: movement.reason,
        }),
      });
      setMovement({ ...movement, amount: '', reason: '' });
      onNotice('Movimiento registrado.');
      load();
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const closeDay = async (event) => {
    event.preventDefault();
    try {
      const result = await api(`/cash/close?date=${date}`, {
        method: 'POST',
        pin: close.pin,
        body: JSON.stringify({
          countedCents: Math.round(Number(close.counted) * 100),
          notes: close.notes,
        }),
      });
      onNotice(`Corte cerrado. Diferencia: ${money(result.differenceCents)}.`);
      setClose({ counted: '', notes: '', pin: '' });
      load();
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  return (
    <section className="stack">
      <div className="metrics">
        <Metric label="Ventas" value={money(dashboard?.salesCents ?? 0)} note={`${dashboard?.salesCount ?? 0} tickets`} />
        <Metric label="Efectivo" value={money(summary?.cashSalesCents ?? 0)} note="Ventas en efectivo" />
        <Metric label="Tarjeta" value={money(summary?.cardSalesCents ?? 0)} note="Ventas con tarjeta" />
        <Metric label="Esperado en caja" value={money(summary?.expectedCents ?? 0)} note="Fondo + efectivo − gastos" />
        <Metric label="Comisiones del día" value={money(dashboard?.commissionCents ?? 0)} note="Por pagar a empleados" />
      </div>

      <div className="grid two">
        <div className="panel">
          <h2>Movimientos de caja</h2>
          <form className="inline" onSubmit={addMovement}>
            <select value={movement.kind} onChange={(e) => setMovement({ ...movement, kind: e.target.value })}>
              <option value="fondo">Fondo</option>
              <option value="ingreso">Ingreso</option>
              <option value="gasto">Gasto</option>
              <option value="retiro">Retiro</option>
            </select>
            <input type="number" step="0.01" min="0.01" placeholder="Monto" value={movement.amount}
              onChange={(e) => setMovement({ ...movement, amount: e.target.value })} required />
            <input placeholder="Motivo" value={movement.reason}
              onChange={(e) => setMovement({ ...movement, reason: e.target.value })} />
            <button type="submit">Agregar</button>
          </form>
          <div className="list">
            {movements.map((item) => (
              <article key={item.id} className="row">
                <div className="grow">
                  <strong>{item.kind}</strong>
                  <span>{item.reason || 'Sin motivo'}</span>
                </div>
                <strong>{money(item.amountCents)}</strong>
              </article>
            ))}
            {movements.length === 0 && <p className="muted">Sin movimientos hoy.</p>}
          </div>

          <h2 style={{ marginTop: 18 }}>Ventas del día</h2>
          <table>
            <thead>
              <tr><th>Folio</th><th>Cliente</th><th>Método</th><th>Total</th><th></th></tr>
            </thead>
            <tbody>
              {sales.map((sale) => (
                <tr key={sale.id}>
                  <td>{sale.folio}</td>
                  <td>{sale.clientName || '—'}</td>
                  <td>{sale.paymentMethod}</td>
                  <td>{money(sale.totalCents)}</td>
                  <td><button onClick={() => onTicket(sale.id)}>Ticket</button></td>
                </tr>
              ))}
            </tbody>
          </table>
          {sales.length === 0 && <p className="muted">Sin ventas hoy.</p>}
        </div>

        <div className="panel">
          <h2>Corte del día</h2>
          {summary?.closing ? (
            <div className="closing">
              <p>Cerrado con {money(summary.closing.countedCents)} contados.</p>
              <p className={summary.closing.differenceCents === 0 ? 'ok-text' : 'pending'}>
                Diferencia: {money(summary.closing.differenceCents)}
              </p>
              {summary.closing.notes && <p className="muted">{summary.closing.notes}</p>}
            </div>
          ) : (
            <form onSubmit={closeDay}>
              <label>Efectivo contado
                <input type="number" step="0.01" min="0" value={close.counted}
                  onChange={(e) => setClose({ ...close, counted: e.target.value })} required />
              </label>
              <label>Observaciones
                <input value={close.notes} onChange={(e) => setClose({ ...close, notes: e.target.value })} />
              </label>
              <label>PIN de dueño
                <input type="password" inputMode="numeric" value={close.pin}
                  onChange={(e) => setClose({ ...close, pin: e.target.value })} placeholder="4 a 8 dígitos" />
              </label>
              {!settings?.pinConfigured && (
                <p className="pending">Configura un PIN en Ajustes antes de cerrar el corte.</p>
              )}
              <button className="primary" type="submit" disabled={!settings?.pinConfigured || !close.pin}>
                Cerrar corte
              </button>
            </form>
          )}

          <h2>Últimos cortes</h2>
          <div className="list">
            {closings.map((item) => (
              <article key={item.id} className="row">
                <div className="grow">
                  <strong>{item.date}</strong>
                  <span>Esperado {money(item.expectedCents)} · Contado {money(item.countedCents)}</span>
                </div>
                <strong className={item.differenceCents === 0 ? 'ok-text' : 'pending'}>
                  {money(item.differenceCents)}
                </strong>
              </article>
            ))}
            {closings.length === 0 && <p className="muted">Todavía no hay cortes.</p>}
          </div>
        </div>
      </div>

    </section>
  );
}

function Metric({ label, value, note }) {
  return (
    <article className="metric">
      <span>{label}</span>
      <strong>{value}</strong>
      <small>{note}</small>
    </article>
  );
}

function Reportes({ onError }) {
  const [from, setFrom] = useState(monday());
  const [to, setTo] = useState(today());
  const [report, setReport] = useState(null);

  const load = async () => {
    try {
      setReport(await api(`/reports?from=${from}&to=${to}`));
    } catch (problem) {
      onError(problem);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const setMonth = () => {
    const now = new Date();
    setFrom(new Date(now.getFullYear(), now.getMonth(), 1).toLocaleDateString('en-CA'));
    setTo(today());
  };

  return (
    <section className="stack">
      <div className="panel">
        <h2>Reporte por periodo</h2>
        <div className="filters">
          <label>Desde <input type="date" value={from} onChange={(e) => setFrom(e.target.value)} /></label>
          <label>Hasta <input type="date" value={to} onChange={(e) => setTo(e.target.value)} /></label>
          <button onClick={load}>Consultar</button>
          <button onClick={() => { setFrom(monday()); setTo(today()); }}>Esta semana</button>
          <button onClick={setMonth}>Este mes</button>
          <a className="link-button" href={`/api/reports/export?from=${from}&to=${to}`}>Exportar CSV</a>
        </div>
        <p className="muted">El reporte solo lee ventas pagadas; no incluye turnos cancelados.</p>
      </div>

      {report && (
        <>
          <div className="metrics">
            <Metric label="Ventas" value={money(report.salesCents)} note={`${report.salesCount} tickets`} />
            <Metric label="Ticket promedio" value={money(report.averageTicketCents)} note="Por venta" />
            <Metric label="Comisiones" value={money(report.commissionCents)} note="Por pagar" />
            <Metric label="Efectivo" value={money(report.cashCents)} note="Entra a caja" />
            <Metric label="Tarjeta + transferencia" value={money(report.cardCents + report.transferCents)} note="No entra a caja" />
            <Metric label="Stock bajo" value={String(report.lowStockCount)} note="Productos ≤ 3" />
          </div>

          <div className="grid two">
            <div className="panel">
              <h2>Por empleado</h2>
              <table>
                <thead>
                  <tr><th>Empleado</th><th>Servicios</th><th>Vendido</th><th>Comisión</th></tr>
                </thead>
                <tbody>
                  {report.employees.map((row) => (
                    <tr key={row.employeeId}>
                      <td>{row.name}</td>
                      <td>{row.services}</td>
                      <td>{money(row.salesCents)}</td>
                      <td>{money(row.commissionCents)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <div className="panel">
              <h2>Por servicio</h2>
              <table>
                <thead>
                  <tr><th>Servicio</th><th>Cantidad</th><th>Importe</th><th>Comisión</th></tr>
                </thead>
                <tbody>
                  {report.services.map((row) => (
                    <tr key={row.description}>
                      <td>{row.description}</td>
                      <td>{row.quantity}</td>
                      <td>{money(row.amountCents)}</td>
                      <td>{money(row.commissionCents)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {report.services.length === 0 && <p className="muted">Sin servicios en el periodo.</p>}
            </div>
          </div>

          <div className="panel">
            <h2>Por día</h2>
            <table>
              <thead>
                <tr><th>Día</th><th>Tickets</th><th>Ventas</th></tr>
              </thead>
              <tbody>
                {report.days.map((row) => (
                  <tr key={row.date}>
                    <td>{row.date}</td>
                    <td>{row.count}</td>
                    <td>{money(row.salesCents)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            {report.days.length === 0 && <p className="muted">Sin ventas en el periodo.</p>}
          </div>
        </>
      )}
    </section>
  );
}

function Ajustes({ license, setLicense, settings, setSettings, employees, services, products, onReload, onError, onNotice }) {
  const [content, setContent] = useState('');
  const [businessName, setBusinessName] = useState('');
  const [pinForm, setPinForm] = useState({ current: '', next: '', confirm: '' });
  const [employee, setEmployee] = useState({ name: '', commissionPercent: 40 });
  const [service, setService] = useState({ name: '', price: '', commissionPercent: 40, durationMinutes: 30 });
  const [product, setProduct] = useState({ name: '', price: '', stock: 0, commissionPercent: 10 });
  const [stockForm, setStockForm] = useState(null);
  const [lastBackup, setLastBackup] = useState(null);
  const [generatedRecovery, setGeneratedRecovery] = useState('');
  const [resetPin, setResetPin] = useState(null);

  useEffect(() => {
    api('/backup').then(setLastBackup).catch(() => {});
  }, []);

  useEffect(() => {
    if (settings?.businessName) setBusinessName(settings.businessName);
  }, [settings]);

  const saveBusiness = async (event) => {
    event.preventDefault();
    try {
      const result = await api('/settings/business', {
        method: 'POST',
        body: JSON.stringify({ name: businessName }),
      });
      setSettings({ ...settings, businessName: result.businessName });
      onNotice('Nombre del negocio guardado.');
    } catch (problem) {
      onError(problem);
    }
  };

  const savePin = async (event) => {
    event.preventDefault();
    if (pinForm.next !== pinForm.confirm) {
      onError(new Error('El PIN nuevo y su confirmación no coinciden.'));
      return;
    }
    try {
      await api('/settings/pin', {
        method: 'POST',
        body: JSON.stringify({ currentPin: pinForm.current, newPin: pinForm.next }),
      });
      setPinForm({ current: '', next: '', confirm: '' });
      setSettings({ ...settings, pinConfigured: true });
      onNotice('PIN actualizado. Se pedirá para cerrar caja y liquidar.');
    } catch (problem) {
      onError(problem);
    }
  };

  const importLicense = async () => {
    try {
      const info = await api('/license', {
        method: 'POST',
        body: JSON.stringify({ content }),
      });
      setLicense(info);
      setContent('');
      onNotice('Licencia importada.');
    } catch (problem) {
      onError(problem);
    }
  };

  const readFile = async (event) => {
    const file = event.target.files?.[0];
    if (!file) return;
    setContent(await file.text());
  };

  const backup = async () => {
    try {
      const info = await api('/backup', { method: 'POST' });
      setLastBackup(info);
      onNotice(`Respaldo creado: ${info.path}`);
    } catch (problem) {
      onError(problem);
    }
  };

  const addEmployee = async (event) => {
    event.preventDefault();
    try {
      await api('/employees', {
        method: 'POST',
        body: JSON.stringify({ name: employee.name, commissionPercent: Number(employee.commissionPercent) }),
      });
      setEmployee({ name: '', commissionPercent: 40 });
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const addService = async (event) => {
    event.preventDefault();
    try {
      await api('/services', {
        method: 'POST',
        body: JSON.stringify({
          name: service.name,
          priceCents: Math.round(Number(service.price) * 100),
          commissionPercent: Number(service.commissionPercent),
          durationMinutes: Number(service.durationMinutes),
        }),
      });
      setService({ name: '', price: '', commissionPercent: 40, durationMinutes: 30 });
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const addProduct = async (event) => {
    event.preventDefault();
    try {
      await api('/products', {
        method: 'POST',
        body: JSON.stringify({
          name: product.name,
          priceCents: Math.round(Number(product.price) * 100),
          stock: Number(product.stock),
          commissionPercent: Number(product.commissionPercent),
        }),
      });
      setProduct({ name: '', price: '', stock: 0, commissionPercent: 10 });
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const generateRecovery = async () => {
    try {
      const result = await api('/settings/recovery', {
        method: 'POST',
        body: JSON.stringify({ currentPin: pinForm.current }),
      });
      setGeneratedRecovery(result.code);
    } catch (problem) {
      onError(problem);
    }
  };

  const recoverPin = async (event) => {
    event.preventDefault();
    if (resetPin.next !== resetPin.confirm) {
      onError(new Error('El PIN nuevo y su confirmación no coinciden.'));
      return;
    }
    try {
      await api('/settings/pin/recover', {
        method: 'POST',
        body: JSON.stringify({ code: resetPin.code, newPin: resetPin.next }),
      });
      setResetPin(null);
      setSettings({ ...settings, pinConfigured: true });
      onNotice('PIN restablecido con el código de recuperación.');
    } catch (problem) {
      onError(problem);
    }
  };

  const restock = async (event) => {
    event.preventDefault();
    try {
      await api(`/products/${stockForm.product.id}/restock`, {
        method: 'POST',
        body: JSON.stringify({
          quantity: Number(stockForm.quantity),
          reason: stockForm.reason,
        }),
      });
      setStockForm(null);
      onNotice('Stock actualizado.');
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  const toggle = async (path, id, active) => {
    try {
      await api(`${path}/${id}/active`, {
        method: 'POST',
        body: JSON.stringify({ active: !active }),
      });
      onReload();
    } catch (problem) {
      onError(problem);
    }
  };

  return (
    <section className="stack">
      <div className="grid two">
        <div className="panel">
          <h2>Licencia</h2>
          {license ? (
            <>
              <p><strong>{license.status.title}</strong></p>
              <p className="muted">{license.status.detail}</p>
              <ul className="plain">
                <li>Cliente: {license.status.customer || '—'}</li>
                <li>Folio: {license.status.licenseId || '—'}</li>
                <li>Soporte hasta: {license.status.supportUntil || '—'}</li>
                <li>Días de prueba: {license.status.trialDaysRemaining}</li>
              </ul>
            </>
          ) : <p className="muted">Consultando licencia…</p>}
          <label>Pegar licencia
            <textarea rows="4" value={content} onChange={(e) => setContent(e.target.value)} />
          </label>
          <div className="inline">
            <input type="file" accept=".sml,.poslic,.txt" onChange={readFile} />
            <button className="primary" disabled={!content.trim()} onClick={importLicense}>Importar</button>
          </div>
        </div>

        <div className="panel">
          <h2>Respaldo</h2>
          <p className="muted">Copia consistente de la base con verificación de integridad.</p>
          <button className="primary" onClick={backup}>Crear respaldo ahora</button>
          <p className="muted">
            Último respaldo: {lastBackup
              ? new Date(lastBackup.createdAt).toLocaleString('es-MX')
              : 'sin respaldos'}
          </p>
          <p className="muted">
            Se crea uno automáticamente al abrir si no hay uno del día.
            El reporte de salud se publica para el panel del dueño.
          </p>
        </div>
      </div>

      <div className="grid two">
        <form className="panel" onSubmit={saveBusiness}>
          <h2>Nombre del negocio</h2>
          <p className="muted">Aparece en el ticket que se entrega al cliente.</p>
          <label>Nombre
            <input value={businessName} onChange={(e) => setBusinessName(e.target.value)} required />
          </label>
          <button type="submit">Guardar nombre</button>
        </form>

        <form className="panel" onSubmit={savePin}>
          <h2>PIN de dueño</h2>
          <p className="muted">Se pide para cerrar caja y liquidar comisiones. Nunca se guarda en texto plano.</p>
          {settings?.pinConfigured && (
            <label>PIN actual
              <input type="password" inputMode="numeric" value={pinForm.current}
                onChange={(e) => setPinForm({ ...pinForm, current: e.target.value })} />
            </label>
          )}
          <div className="two-fields">
            <label>PIN nuevo
              <input type="password" inputMode="numeric" value={pinForm.next}
                onChange={(e) => setPinForm({ ...pinForm, next: e.target.value })} required />
            </label>
            <label>Confirmar
              <input type="password" inputMode="numeric" value={pinForm.confirm}
                onChange={(e) => setPinForm({ ...pinForm, confirm: e.target.value })} required />
            </label>
          </div>
          <button className="primary" type="submit">
            {settings?.pinConfigured ? 'Cambiar PIN' : 'Configurar PIN'}
          </button>
          <div className="inline" style={{ marginTop: 10 }}>
            {settings?.pinConfigured && (
              <button type="button" onClick={generateRecovery}>
                Generar código de recuperación
              </button>
            )}
            <button type="button" className="ghost"
              onClick={() => setResetPin({ code: '', next: '', confirm: '' })}>
              ¿Olvidaste el PIN?
            </button>
          </div>
        </form>
      </div>

      <div className="grid three">
        <div className="panel">
          <h2>Empleados</h2>
          <form onSubmit={addEmployee} className="stack-form">
            <input placeholder="Nombre" value={employee.name}
              onChange={(e) => setEmployee({ ...employee, name: e.target.value })} required />
            <label>Comisión % <input type="number" min="0" max="100" value={employee.commissionPercent}
              onChange={(e) => setEmployee({ ...employee, commissionPercent: e.target.value })} /></label>
            <button type="submit">Agregar</button>
          </form>
          <div className="list">
            {employees.length === 0 && <p className="muted">Sin empleados todavía.</p>}
            {employees.map((item) => (
              <article key={item.id} className="row">
                <div className="grow"><strong>{item.name}</strong><span>{item.commissionPercent}%</span></div>
                <button className="ghost" onClick={() => toggle('/employees', item.id, item.active)}>
                  {item.active ? 'Desactivar' : 'Activar'}
                </button>
              </article>
            ))}
          </div>
        </div>

        <div className="panel">
          <h2>Servicios</h2>
          <form onSubmit={addService} className="stack-form">
            <input placeholder="Nombre" value={service.name}
              onChange={(e) => setService({ ...service, name: e.target.value })} required />
            <input type="number" step="0.01" placeholder="Precio" value={service.price}
              onChange={(e) => setService({ ...service, price: e.target.value })} required />
            <label>Comisión % <input type="number" min="0" max="100" value={service.commissionPercent}
              onChange={(e) => setService({ ...service, commissionPercent: e.target.value })} /></label>
            <label>Minutos <input type="number" min="5" max="480" value={service.durationMinutes}
              onChange={(e) => setService({ ...service, durationMinutes: e.target.value })} /></label>
            <button type="submit">Agregar</button>
          </form>
          <div className="list">
            {services.length === 0 && <p className="muted">Sin servicios todavía.</p>}
            {services.map((item) => (
              <article key={item.id} className="row">
                <div className="grow"><strong>{item.name}</strong><span>{money(item.priceCents)} · {item.commissionPercent}%</span></div>
                <button className="ghost" onClick={() => toggle('/services', item.id, item.active)}>
                  {item.active ? 'Desactivar' : 'Activar'}
                </button>
              </article>
            ))}
          </div>
        </div>

        <div className="panel">
          <h2>Productos</h2>
          <form onSubmit={addProduct} className="stack-form">
            <input placeholder="Nombre" value={product.name}
              onChange={(e) => setProduct({ ...product, name: e.target.value })} required />
            <input type="number" step="0.01" placeholder="Precio" value={product.price}
              onChange={(e) => setProduct({ ...product, price: e.target.value })} required />
            <label>Stock <input type="number" min="0" value={product.stock}
              onChange={(e) => setProduct({ ...product, stock: e.target.value })} /></label>
            <label>Comisión % <input type="number" min="0" max="100" value={product.commissionPercent}
              onChange={(e) => setProduct({ ...product, commissionPercent: e.target.value })} /></label>
            <button type="submit">Agregar</button>
          </form>
          <div className="list">
            {products.length === 0 && <p className="muted">Sin productos todavía.</p>}
            {products.map((item) => (
              <article key={item.id} className="row">
                <div className="grow">
                  <strong>{item.name}</strong>
                  <span className={item.stock <= 3 ? 'pending' : ''}>
                    {money(item.priceCents)} · stock {item.stock}{item.stock <= 3 ? ' · bajo' : ''}
                  </span>
                </div>
                <div className="actions">
                  <button onClick={() => setStockForm({ product: item, quantity: '', reason: '' })}>
                    Reponer
                  </button>
                  <button className="ghost" onClick={() => toggle('/products', item.id, item.active)}>
                    {item.active ? 'Desactivar' : 'Activar'}
                  </button>
                </div>
              </article>
            ))}
          </div>
        </div>
      </div>

      {resetPin && (
        <div className="overlay" role="dialog" aria-modal="true">
          <form className="modal" onSubmit={recoverPin}>
            <div className="modal-head">
              <h2>Restablecer PIN</h2>
              <button type="button" className="ghost" onClick={() => setResetPin(null)}>Cerrar</button>
            </div>
            <p className="muted">
              Usa el código de 8 dígitos que se mostró al configurar la app o que generaste aquí.
            </p>
            <label>Código de recuperación
              <input value={resetPin.code} inputMode="numeric"
                onChange={(e) => setResetPin({ ...resetPin, code: e.target.value })} required />
            </label>
            <div className="two-fields">
              <label>PIN nuevo
                <input type="password" inputMode="numeric" value={resetPin.next}
                  onChange={(e) => setResetPin({ ...resetPin, next: e.target.value })} required />
              </label>
              <label>Confirmar
                <input type="password" inputMode="numeric" value={resetPin.confirm}
                  onChange={(e) => setResetPin({ ...resetPin, confirm: e.target.value })} required />
              </label>
            </div>
            <button className="primary" type="submit">Restablecer PIN</button>
          </form>
        </div>
      )}

      <RecoveryCodeModal code={generatedRecovery} onClose={() => setGeneratedRecovery('')}
        title="Guarda este código" />

      {stockForm && (
        <div className="overlay" role="dialog" aria-modal="true">
          <form className="modal" onSubmit={restock}>
            <div className="modal-head">
              <h2>Reponer {stockForm.product.name}</h2>
              <button type="button" className="ghost" onClick={() => setStockForm(null)}>Cerrar</button>
            </div>
            <p className="muted">Stock actual: {stockForm.product.stock}</p>
            <label>Cantidad
              <input type="number" min="1" value={stockForm.quantity}
                onChange={(e) => setStockForm({ ...stockForm, quantity: e.target.value })} required />
            </label>
            <label>Motivo
              <input value={stockForm.reason}
                onChange={(e) => setStockForm({ ...stockForm, reason: e.target.value })}
                placeholder="Compra a proveedor" />
            </label>
            <button className="primary" type="submit">Sumar al stock</button>
          </form>
        </div>
      )}
    </section>
  );
}

function TicketModal({ ticket, onClose }) {
  if (!ticket) return null;

  return (
    <div className="overlay" role="dialog" aria-modal="true">
      <div className="modal">
        <div className="modal-head">
          <h2>Ticket</h2>
          <button className="ghost" onClick={onClose}>Cerrar</button>
        </div>
        <pre className="ticket-print">{ticket.text}</pre>
        <div className="actions">
          <button className="primary" onClick={() => window.print()}>Imprimir</button>
          <button onClick={onClose}>Listo</button>
        </div>
      </div>
    </div>
  );
}

function SetupModal({ settings, onDone, onError }) {
  const [form, setForm] = useState({
    businessName: settings?.businessName || 'Estilo Maestro',
    ownerName: 'Dueño',
    pin: '',
    confirm: '',
    useExampleCatalog: true,
  });

  const submit = async (event) => {
    event.preventDefault();
    if (form.pin !== form.confirm) {
      onError(new Error('El PIN y su confirmación no coinciden.'));
      return;
    }

    try {
      const result = await api('/setup', {
        method: 'POST',
        body: JSON.stringify({
          businessName: form.businessName,
          ownerName: form.ownerName,
          pin: form.pin,
          useExampleCatalog: form.useExampleCatalog,
        }),
      });
      onDone(result);
    } catch (problem) {
      onError(problem);
    }
  };

  return (
    <div className="overlay" role="dialog" aria-modal="true">
      <form className="modal setup" onSubmit={submit}>
        <h2>Configura tu barbería</h2>
        <p className="muted">
          Tres datos y quedas listo. Podrás cambiarlos después en Ajustes.
        </p>

        <label>Nombre del negocio
          <input value={form.businessName}
            onChange={(e) => setForm({ ...form, businessName: e.target.value })} required />
        </label>
        <label>Tu nombre (dueño o encargado)
          <input value={form.ownerName}
            onChange={(e) => setForm({ ...form, ownerName: e.target.value })} required />
        </label>
        <div className="two-fields">
          <label>PIN de 4 a 8 dígitos
            <input type="password" inputMode="numeric" value={form.pin}
              onChange={(e) => setForm({ ...form, pin: e.target.value })} required />
          </label>
          <label>Confirmar PIN
            <input type="password" inputMode="numeric" value={form.confirm}
              onChange={(e) => setForm({ ...form, confirm: e.target.value })} required />
          </label>
        </div>

        <label className="check">
          <input type="checkbox" checked={form.useExampleCatalog}
            onChange={(e) => setForm({ ...form, useExampleCatalog: e.target.checked })} />
          <span>Empezar con servicios y productos de ejemplo (puedes editarlos)</span>
        </label>

        <p className="muted small">
          El PIN se pide para cerrar caja y liquidar comisiones. Se guarda cifrado.
        </p>

        <button className="primary" type="submit">Empezar a operar</button>
      </form>
    </div>
  );
}

function RecoveryCodeModal({ code, onClose, title = 'Código de recuperación' }) {
  if (!code) return null;

  const copy = async () => {
    try { await navigator.clipboard.writeText(code); } catch { /* sin portapapeles */ }
  };

  return (
    <div className="overlay" role="dialog" aria-modal="true">
      <div className="modal">
        <div className="modal-head">
          <h2>{title}</h2>
          <button className="ghost" onClick={onClose}>Cerrar</button>
        </div>
        <p className="muted">
          Guárdalo en un lugar seguro. Con este código puedes restablecer el PIN
          si lo olvidas. No se vuelve a mostrar.
        </p>
        <pre className="recovery-code">{code}</pre>
        <div className="actions">
          <button onClick={copy}>Copiar</button>
          <button className="primary" onClick={onClose}>Ya lo guardé</button>
        </div>
      </div>
    </div>
  );
}
