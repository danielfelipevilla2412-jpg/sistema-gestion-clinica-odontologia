// =============================================
// SMILETRACK — GESTIÓN DE FACTURAS (app.js)
// =============================================

// Obtiene elemento del DOM con manejo seguro de null
const safeGetElement = (id) => {
  const el = document.getElementById(id);
  if (!el) console.warn(`[SmileTrack] Elemento no encontrado: #${id}`);
  return el;
};

// Formatea número como moneda colombiana (COP)
const formatCurrency = (num) => {
  const formattedAmount = new Intl.NumberFormat('es-CO', {
    minimumFractionDigits: 0,
    maximumFractionDigits: 2
  }).format(Number(num) || 0);
  return `$${formattedAmount} COP`;
};

const getApiErrorMessage = (response, fallback) => {
  if (response?.message) return response.message;
  if (response?.detail) return response.detail;
  if (response?.errors && typeof response.errors === 'object') {
    const errors = Object.values(response.errors).flat().filter(Boolean);
    if (errors.length) return errors.join(' ');
  }
  return fallback;
};

// Extrae valor numérico de string con formato de moneda
const parseCurrency = (str) => {
  const normalized = String(str).trim().replace(/[^0-9,.-]/g, '');
  const amount = normalized.includes(',')
    ? Number(normalized.replace(/\./g, '').replace(',', '.'))
    : Number(normalized.replace(/\./g, ''));
  return Number.isFinite(amount) ? amount : 0;
};

// Muestra notificación usando el servicio compartido del layout cuando está
// disponible; si no, cae al contenedor local para mantener compatibilidad.
const showToast = (message, type = 'success') => {
  const service = window.ToastService;
  if (service && typeof service[type] === 'function') {
    const titles = { success: 'Éxito', error: 'Error', info: 'Información' };
    service[type](titles[type] || 'Aviso', message);
    return;
  }

  const toastContainer = safeGetElement('toastContainer') || safeGetElement('toast-container');
  if (!toastContainer) return;

  const toast = document.createElement('div');
  toast.className = `toast toast-${type}`;
  toast.setAttribute('role', 'alert');

  const icon = type === 'error' ? 'error' : type === 'info' ? 'info' : 'check_circle';
  const title = type === 'error' ? 'Error' : type === 'info' ? 'Información' : 'Éxito';

  toast.innerHTML = `
    <span class="material-symbols-outlined toast-icon" aria-hidden="true">${icon}</span>
    <div class="toast-content">
      <p class="toast-title">${title}</p>
      <p class="toast-message">${message}</p>
    </div>
    <button class="toast-close" type="button" aria-label="Cerrar notificación">×</button>
  `;

  toastContainer.appendChild(toast);

  requestAnimationFrame(() => toast.classList.add('show'));

  const closeBtn = toast.querySelector('.toast-close');
  if (closeBtn) {
    closeBtn.addEventListener('click', () => {
      toast.classList.remove('show');
      setTimeout(() => toast.remove(), 250);
    });
  }

  const autoCloseTimeout = setTimeout(() => {
    toast.classList.remove('show');
    setTimeout(() => toast.remove(), 250);
  }, 4500);

  toast._autoCloseTimeout = autoCloseTimeout;
};

// Recalcula subtotal, descuentos y total de la factura
const recalculateInvoice = () => {
  let subtotal = 0;
  let totalDiscount = 0;

  const itemsBody = safeGetElement('invoiceItemsBody');
  if (!itemsBody) return;

  itemsBody.querySelectorAll('tr').forEach(row => {
    const price = parseFloat(row.dataset.price) || 0;
    const discount = parseFloat(row.dataset.discount) || 0;
    subtotal += price;
    totalDiscount += discount;
  });

  const total = subtotal - totalDiscount;

  const subtotalEl = safeGetElement('invoiceSubtotal');
  const discountEl = safeGetElement('invoiceDiscount');
  const ivaEl = safeGetElement('invoiceIva');
  const totalEl = safeGetElement('invoiceTotal');

  if (subtotalEl) subtotalEl.textContent = formatCurrency(subtotal);
  if (discountEl) discountEl.textContent = totalDiscount > 0 ? `- ${formatCurrency(totalDiscount)}` : '$0 COP';
  if (ivaEl) ivaEl.textContent = '$0 COP';
  if (totalEl) totalEl.textContent = formatCurrency(total);

};

// Crea fila de tabla para un servicio con datos y atributos ARIA
const createInvoiceRow = (serviceData) => {
  const { title, desc, price, discount, serviceId } = serviceData;
  
  const row = document.createElement('tr');
  row.dataset.price = price;
  row.dataset.discount = discount;
  // id_servicio real (tabla Servicio en SQL Server); vacío si es un ítem
  // libre sin servicio de catálogo asociado (ej. la opción de ejemplo "consulta").
  row.dataset.serviceId = /^\d+$/.test(String(serviceId)) ? serviceId : '';
  row.dataset.title = title;
  row.dataset.desc = desc;
  row.setAttribute('role', 'row');

  row.innerHTML = `
    <td>
      <span class="item-desc">${title}</span>
      <div class="item-sub">${desc}</div>
    </td>
    <td class="text-center">1</td>
    <td class="text-right">${formatCurrency(price)}</td>
    <td class="text-right ${discount > 0 ? 'item-discount' : ''}">
      ${discount > 0 ? formatCurrency(discount) : '—'}
    </td>
    <td class="text-right item-total">${formatCurrency(price - discount)}</td>
    <td class="text-center no-print">
      <button class="btn-delete" type="button" title="Eliminar" aria-label="Eliminar ${title} de la factura"><span class="material-symbols-outlined" aria-hidden="true">close</span></button>
    </td>
  `;
  
  return row;
};

// Añade servicio seleccionado a la tabla de items
const addService = () => {
  if (window.isPaid) {
    showToast('No se pueden añadir servicios a una factura pagada', 'error');
    return;
  }

  const servicioSelect = safeGetElement('servicioSelect');
  if (!servicioSelect) return;

  const option = servicioSelect.options[servicioSelect.selectedIndex];
  if (!option?.value) return;
  const serviceId = option.value;
  const price = parseFloat(option.dataset.price);
  const desc = option.dataset.desc;
  const title = option.text.split(' - ')[0];

  // Aplica descuento automático para consultas de ejemplo
  const discount = serviceId === 'consulta' ? 5000 : 0;

  const row = createInvoiceRow({ title, desc, price, discount, serviceId });
  
  const itemsBody = safeGetElement('invoiceItemsBody');
  if (itemsBody) {
    itemsBody.appendChild(row);
    recalculateInvoice();
    showToast(`Añadido: ${title}`);
  }
};

// Maneja eliminación de items con event delegation
const initDeleteHandlers = () => {
  const itemsBody = safeGetElement('invoiceItemsBody');
  if (!itemsBody) return;

  itemsBody.addEventListener('click', (e) => {
    const btn = e.target.closest('.btn-delete');
    if (!btn) return;

    if (window.isPaid) {
      showToast('No se pueden modificar facturas pagadas', 'error');
      return;
    }

    const row = btn.closest('tr');
    const title = row?.querySelector('.item-desc')?.textContent || 'item';
    
    row.remove();
    recalculateInvoice();
    showToast(`Eliminado: ${title}`, 'info');
  });

  // Soporte para teclado en botones de eliminar
  itemsBody.addEventListener('keydown', (e) => {
    if ((e.key === 'Enter' || e.key === ' ') && e.target.closest('.btn-delete')) {
      e.preventDefault();
      e.target.click();
    }
  });
};

// Actualiza el paciente mostrado en el header de la factura al cambiar selección
const initPatientSelect = () => {
  const pacienteSelect = safeGetElement('pacienteSelect');
  const patientNameEl = safeGetElement('invoicePatientName');
  const patientDocEl = safeGetElement('invoicePatientDoc');

  if (pacienteSelect && patientNameEl && patientDocEl) {
    const updatePatient = () => {
      const option = pacienteSelect.options[pacienteSelect.selectedIndex];
      if (!option.value) {
        patientNameEl.textContent = 'Seleccione un paciente';
        patientDocEl.textContent = '—';
        return;
      }
      patientNameEl.textContent = option.text;
      patientDocEl.textContent = '—';
    };

    pacienteSelect.addEventListener('change', updatePatient);
    updatePatient();
  }
};

// Actualiza profesional mostrado en header al cambiar selección
const initProfessionalSelect = () => {
  const profesionalSelect = safeGetElement('profesionalSelect');
  const invoiceProfessional = safeGetElement('invoiceProfessional');

  if (profesionalSelect && invoiceProfessional) {
    const updateProfessional = () => {
      const option = profesionalSelect.options[profesionalSelect.selectedIndex];
      invoiceProfessional.textContent = option.value ? option.textContent.trim() : 'Seleccione un profesional';
    };
    profesionalSelect.addEventListener('change', updateProfessional);
    updateProfessional();
  }
};

// Normaliza el abono y valida que esté dentro del saldo pendiente.
const initPrint = () => {
  const btnPrint = safeGetElement('btnPrint');
  if (btnPrint) {
    btnPrint.addEventListener('click', () => {
      window.print();
    });
  }
};

// Construye el payload de ítems (uno por fila de la tabla) para la API real.
// El descuento se incorpora al precio unitario efectivo de la línea, porque
// la tabla Detalle_Factura no modela descuentos por separado.
  const buildInvoiceItemsPayload = () => {
  const itemsBody = safeGetElement('invoiceItemsBody');
  if (!itemsBody) return [];

  return Array.from(itemsBody.querySelectorAll('tr')).map(row => {
    const price = parseFloat(row.dataset.price) || 0;
    const discount = parseFloat(row.dataset.discount) || 0;
    const idServicio = row.dataset.serviceId ? parseInt(row.dataset.serviceId, 10) : null;
    const descripcionBase = row.dataset.title || row.querySelector('.item-desc')?.textContent || 'Servicio';
    const descripcion = discount > 0 ? `${descripcionBase} (desc. ${formatCurrency(discount)})` : descripcionBase;

    return {
      idServicio,
      descripcion,
      cantidad: 1,
      precioUnitario: price,
      descuento: discount
    };
  });
};

const initPayment = () => {
  const button = safeGetElement('btnEmitirFactura');
  button?.addEventListener('click', async () => {
    const idPaciente = Number(safeGetElement('pacienteSelect')?.value);
    const idProfesional = Number(safeGetElement('profesionalSelect')?.value);
    const detalles = buildInvoiceItemsPayload();
    if (!idPaciente || !idProfesional || !detalles.length) {
      showToast('Selecciona paciente, profesional y añade al menos un servicio.', 'error');
      return;
    }

    button.disabled = true;
    try {
      const respuesta = await window.apiRequest('/api/facturas', {
        method: 'POST',
        body: { idPaciente, idProfesional, detalles }
      });
      if (!respuesta?.success || !respuesta.data?.id) {
        throw new Error(getApiErrorMessage(respuesta, 'No fue posible emitir la factura.'));
      }
      window.location.assign('/facturacion-y-pagos/facturas/' + respuesta.data.id + '/pagos');
    } catch (error) {
      showToast(error.message, 'error');
      button.disabled = false;
    }
  });
};

const formatInvoiceDate = (value, includeTime = false) => {
  if (!value) return '—';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '—';
  return new Intl.DateTimeFormat('es-CO', includeTime
    ? { dateStyle: 'medium', timeStyle: 'short' }
    : { dateStyle: 'medium' }).format(date);
};

const addInvoiceCell = (row, value) => {
  const cell = document.createElement('td');
  cell.textContent = value;
  row.appendChild(cell);
};

const renderSavedInvoiceDetail = (invoice) => {
  safeGetElement("savedInvoicePaymentsLink").href = "/facturacion-y-pagos/facturas/" + invoice.id + "/pagos";
  const detail = safeGetElement('savedInvoiceDetail');
  const fields = {
    savedInvoicePatient: invoice.paciente,
    savedInvoiceDocument: invoice.documento,
    savedInvoiceDate: formatInvoiceDate(invoice.fecha),
    savedInvoiceSubtotal: formatCurrency(invoice.subtotal),
    savedInvoiceTotal: formatCurrency(invoice.total),
    savedInvoicePaid: formatCurrency(invoice.montoPagado),
    savedInvoicePending: formatCurrency(invoice.pendiente),
    savedInvoiceStatus: invoice.estado
  };
  Object.entries(fields).forEach(([id, value]) => {
    safeGetElement(id).textContent = value || '—';
  });

  const services = safeGetElement('savedInvoiceServices');
  services.replaceChildren();
  (invoice.detalles || []).forEach((service) => {
    const item = document.createElement('li');
    item.textContent = `${service.descripcion} · ${service.cantidad} × ${formatCurrency(service.precioUnitario)} · Descuento ${formatCurrency(service.descuento)} · Subtotal neto ${formatCurrency(service.subtotal)}`;
    services.appendChild(item);
  });
  if (!invoice.detalles?.length) {
    const item = document.createElement('li');
    item.textContent = 'La factura no tiene servicios detallados.';
    services.appendChild(item);
  }

  const payments = safeGetElement('savedInvoicePayments');
  payments.replaceChildren();
  (invoice.pagos || []).forEach((payment) => {
    const item = document.createElement('li');
    item.textContent = `${formatInvoiceDate(payment.fechaPago, true)} · ${formatCurrency(payment.monto)} · ${payment.metodoPago} · ${payment.estado} · Ref. ${payment.referencia}`;
    payments.appendChild(item);
  });
  if (!invoice.pagos?.length) {
    const item = document.createElement('li');
    item.textContent = 'No hay abonos registrados.';
    payments.appendChild(item);
  }
  detail.hidden = false;
};

const loadSavedInvoiceDetail = async (invoiceId, button) => {
  const message = safeGetElement('savedInvoicesMessage');
  button.disabled = true;
  message.textContent = 'Cargando detalle de la factura...';
  try {
    const response = await window.apiRequest(`/api/facturas/${invoiceId}`);
    if (!response?.success || !response.data) throw new Error(getApiErrorMessage(response, 'No fue posible consultar el detalle.'));
    renderSavedInvoiceDetail(response.data);
    message.textContent = `Detalle de la factura ${response.data.numero}.`;
  } catch (error) {
    message.textContent = error.message || 'No fue posible consultar el detalle de la factura.';
  } finally {
    button.disabled = false;
  }
};

const loadSavedInvoices = async () => {
  const rows = safeGetElement('savedInvoicesRows');
  const message = safeGetElement('savedInvoicesMessage');
  const detail = safeGetElement('savedInvoiceDetail');
  rows.replaceChildren();
  detail.hidden = true;
  message.textContent = 'Consultando facturas guardadas...';

  try {
    const response = await window.apiRequest('/api/facturas');
    if (!response?.success || !Array.isArray(response.data)) throw new Error(getApiErrorMessage(response, 'No fue posible consultar las facturas.'));

    if (response.data.length === 0) {
      message.textContent = 'No hay facturas guardadas.';
      return;
    }

    response.data.forEach((invoice) => {
      const row = document.createElement('tr');
      addInvoiceCell(row, invoice.numero);
      addInvoiceCell(row, formatInvoiceDate(invoice.fecha));
      addInvoiceCell(row, `${invoice.paciente} · ${invoice.documento}`);
      addInvoiceCell(row, invoice.servicios || '—');
      addInvoiceCell(row, formatCurrency(invoice.subtotal));
      addInvoiceCell(row, formatCurrency(invoice.total));
      addInvoiceCell(row, formatCurrency(invoice.montoPagado));
      addInvoiceCell(row, formatCurrency(invoice.pendiente));
      addInvoiceCell(row, invoice.estado);

      const actionCell = document.createElement('td');
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'saved-invoice-select';
      button.textContent = 'Consultar';
      button.setAttribute('aria-label', `Consultar factura ${invoice.numero}`);
      button.addEventListener('click', () => loadSavedInvoiceDetail(invoice.id, button));
      actionCell.appendChild(button);
      row.appendChild(actionCell);
      rows.appendChild(row);
    });
    message.textContent = `${response.data.length} factura(s) consultada(s) desde la base de datos.`;
  } catch (error) {
    message.textContent = error.message || 'No fue posible consultar las facturas guardadas.';
  }
};

const initSavedInvoiceLookup = () => {
  const overlay = safeGetElement('savedInvoicesOverlay');
  const openButton = safeGetElement('btnSavedInvoices');
  const closeButtons = [safeGetElement('savedInvoicesClose'), safeGetElement('savedInvoicesDone')];
  if (!overlay || !openButton) return;

  const close = () => {
    overlay.hidden = true;
    overlay.setAttribute('aria-hidden', 'true');
    openButton.focus();
  };
  openButton.addEventListener('click', openSavedInvoices);
  closeButtons.forEach((button) => button.addEventListener('click', close));
  overlay.addEventListener('click', (event) => {
    if (event.target === overlay) close();
  });
  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && !overlay.hidden) close();
  });
};

const openSavedInvoices = () => {
  const overlay = safeGetElement('savedInvoicesOverlay');
  if (!overlay) return;
  overlay.hidden = false;
  overlay.setAttribute('aria-hidden', 'false');
  safeGetElement('savedInvoicesClose')?.focus();
  loadSavedInvoices();
};

// Función principal de inicialización
const init = () => {
  window.isPaid = false;
  window.currentInvoiceId = null;
  window.currentInvoicePaid = 0;
  window.currentInvoicePending = 0;

  // El sidebar, hamburger, overlay y grupos de navegación los gestiona
  // el sidebar.js compartido del layout (_Layout.cshtml).
  recalculateInvoice();
  initDeleteHandlers();
  initPatientSelect();
  initProfessionalSelect();
  initPrint();
  initPayment();
  initSavedInvoiceLookup();

  const btnAddService = safeGetElement('btnAddService');
  if (btnAddService) {
    const serviceSelect = safeGetElement('servicioSelect');
    const syncAddButton = () => {
      btnAddService.disabled = !serviceSelect?.value || Boolean(window.currentInvoiceId) || window.isPaid;
    };
    serviceSelect?.addEventListener('change', syncAddButton);
    btnAddService.addEventListener('click', () => {
      addService();
      syncAddButton();
    });
    syncAddButton();
  }

  // Limpieza de listeners al unload para evitar memory leaks
  window.addEventListener('beforeunload', () => {
    // Remover listeners en implementación SPA real
  });
};


document.addEventListener('DOMContentLoaded', init);
