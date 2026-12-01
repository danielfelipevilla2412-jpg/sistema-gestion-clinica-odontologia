/**
/* ============================================
 * SMILETRACK — HISTORIA CLÍNICA (historial.js)
 * Lógica con persistencia, accesibilidad y validaciones
 */

// ═══════════════════════════════════════════════════════════════════
//  CONFIGURACIÓN API
// ═══════════════════════════════════════════════════════════════════
const API_BASE = '/api';
const cie10Resultados = new Map();
const diagnosticosSecundarios = new Map();

// ═══════════════════════════════════════════════════════════════════
//  UTILIDADES GLOBALES
// ═══════════════════════════════════════════════════════════════════

// Obtiene elemento del DOM con manejo seguro
const safeGetElement = (id) => {
  const el = document.getElementById(id);
  if (!el) console.warn(`[SmileTrack] Elemento no encontrado: #${id}`);
  return el;
};

// Reduce llamadas a función en eventos frecuentes
const debounce = (fn, delay) => {
  let timeoutId;
  return (...args) => {
    clearTimeout(timeoutId);
    timeoutId = setTimeout(() => fn.apply(this, args), delay);
  };
};

// Muestra notificación temporal con auto-cierre
const showToast = (message, type = 'success') => {
  const toast = safeGetElement('toast');
  if (!toast) return;

  toast.textContent = message;
  toast.className = `toast ${type === 'error' ? 'error' : type === 'warning' ? 'warning' : ''} show`;

  if (toast._timeoutId) clearTimeout(toast._timeoutId);
  toast._timeoutId = setTimeout(() => toast.classList.remove('show'), 3000);
};

// Valida campo de formulario y muestra errores
const validateField = (input) => {
  const group = input.closest('.form-group');
  if (!group) return true;
  
  const errorSpan = group.querySelector('.error-message');
  let valid = true;
  
  if (input.required && !input.value.trim()) {
    valid = false;
  }
  
  if (!valid) {
    input.classList.add('error');
    if (errorSpan) {
      errorSpan.textContent = 'Este campo es requerido';
      errorSpan.classList.add('visible');
    }
    input.setAttribute('aria-invalid', 'true');
  } else {
    input.classList.remove('error');
    if (errorSpan) errorSpan.classList.remove('visible');
    input.removeAttribute('aria-invalid');
  }
  
  return valid;
};

// Valida todos los campos del formulario
const validateForm = (form) => {
  const inputs = form.querySelectorAll('input[required], textarea[required]');
  let allValid = true;
  
  inputs.forEach(input => {
    if (!validateField(input)) allValid = false;
  });
  
  return allValid;
};

// ═══════════════════════════════════════════════════════════════════
//  PERSISTENCIA CON LOCALSTORAGE
// ═══════════════════════════════════════════════════════════════════

// Convierte el JSON persistido del odontograma (registros por instanceID + mapeoFDI)
// en los mapas {numeroDiente: estadoKey} / {numeroDiente: observación} que usa el render
// de solo lectura de esta vista. Mismo formato que guarda st-odo-04-odontograma.
const parseOdontogramaPersistido = (estadoPersistidoRaw) => {
  const tratamientos = {};
  const observaciones = {};
  let mapeoFDI = {};
  let mapeoFDIHistorial = [];
  if (!estadoPersistidoRaw) return { tratamientos, observaciones, mapeoFDI, mapeoFDIHistorial };

  try {
    const persistido = typeof estadoPersistidoRaw === 'string' ? JSON.parse(estadoPersistidoRaw) : estadoPersistidoRaw;
    const registros = persistido?.registros || {};
    mapeoFDI = persistido?.mapeoFDI || {};
    mapeoFDIHistorial = Array.isArray(persistido?.mapeoFDIHistorial)
      ? persistido.mapeoFDIHistorial
      : [];

    Object.entries(registros).forEach(([instanceID, registro]) => {
      const numeroDiente = mapeoFDI[instanceID] || instanceID.match(/^fdi-(\d{2})$/)?.[1];
      if (!numeroDiente) return;
      const tratamientosPieza = registro?.tratamientos || registro?.Tratamientos || [];
      if (!tratamientosPieza.length) return;
      const ultimo = tratamientosPieza[tratamientosPieza.length - 1];
      const key = ultimo?.key || ultimo?.Key;
      const obs = ultimo?.obs || ultimo?.Obs;
      if (key) tratamientos[numeroDiente] = key;
      if (obs) observaciones[numeroDiente] = obs;
    });
  } catch (e) {
    console.warn('No se pudo interpretar el odontograma guardado', e);
  }

  return { tratamientos, observaciones, mapeoFDI, mapeoFDIHistorial };
};

// Yeray (2025) - MIGRACIÓN: parseNotasClinicasPersistidas ya no necesita
// parsear el JSON de ObservacionesGenerales. Las notas clínicas llegan como
// server.notasClinicas (array ya formateado por BuildHistorialPacienteViewModelAsync
// leyendo directamente la tabla Nota_Clinica).
// Se conserva la función por compatibilidad, pero devuelve [] porque las notas
// ya vienen en server.notasClinicas.
const parseNotasClinicasPersistidas = (_estadoPersistidoRaw) => [];

// Fuente de datos real: inyectada por el servidor en window.smiletrackHistoriaData
// (ver Views/Historia_Clinica/st-odo-03-historial/gestion-historial.cshtml).
const historiaStorage = {
  // Yeray (2025) - MIGRACIÓN: las notas clínicas ya no se parsean del JSON de
  // odontograma. Ahora vienen en server.notasClinicas, poblado por el servidor
  // desde la tabla Nota_Clinica en BuildHistorialPacienteViewModelAsync.
  // El historial que ve el profesional es: notas clínicas de BD + citas pasadas.
  load: () => {
    const server = window.smiletrackHistoriaData || {};
    const { tratamientos, observaciones, mapeoFDI, mapeoFDIHistorial } = parseOdontogramaPersistido(server.estadoPersistido);

    // Notas clínicas reales desde Nota_Clinica (inyectadas por el servidor)
    const notasClinicas = Array.isArray(server.notasClinicas) ? server.notasClinicas : [];

    return {
      paciente: {
        id: server.pacienteId ?? null,
        nombre: server.nombre || 'Sin paciente asignado',
        //  — Consumir la ficha enviada por Razor. Si no hay datos reales en BD,
        // se mantiene vacío en lugar de inventar valores por defecto.
        documento: server.paciente?.documento || '',
        tipoDoc: server.paciente?.tipoDocumento || '',
        genero: server.paciente?.genero || '',
        telefono: server.paciente?.telefono || '',
        correo: server.paciente?.correo || '',
        direccion: [server.paciente?.direccion, server.paciente?.ciudad].filter(Boolean).join(', ') || '',
        contactoEmergencia: [server.paciente?.contactoEmergencia, server.paciente?.telefonoEmergencia].filter(Boolean).join(' · ') || '',
        antecedentesMedicos: server.antecedentesMedicos || '',
        proximaCita: server.proximaCita || null,
        fechaNacimiento: server.fechaNacimiento || null,
        grupoSanguineo: server.grupoSanguineo || '',
        codigoHC: server.codigoHC || '',
        alergias: server.alergias || [],
        medicamentos: server.medicamentos || [],
        odontograma: tratamientos,
        observaciones,
        mapeoFDI,
        mapeoFDIHistorial,
        // Notas clínicas reales de BD + historial de citas del paciente
        historial: Array.isArray(server.lineaDeTiempo) && server.lineaDeTiempo.length
          ? server.lineaDeTiempo
          : [...notasClinicas, ...(server.historial || [])],
      }
    };
  }
};

// ═══════════════════════════════════════════════════════════════════
//  FUNCIONES DE UTILIDAD
// ═══════════════════════════════════════════════════════════════════

// Formatea fecha ISO a formato legible
const formatFecha = (isoDate, largo = false) => {
  if (!isoDate) return '';
  const d = new Date(isoDate + 'T12:00:00');
  const opts = largo
    ? { day:'2-digit', month:'long', year:'numeric' }
    : { day:'2-digit', month:'short', year:'numeric' };
  return d.toLocaleDateString('es-CO', opts);
};

// Calcula edad a partir de fecha de nacimiento
const calcEdad = (fechaIso) => {
  if (!fechaIso) return null;
  const hoy = new Date();
  const nac = new Date(fechaIso);
  if (Number.isNaN(nac.getTime())) return null;
  let edad = hoy.getFullYear() - nac.getFullYear();
  const m = hoy.getMonth() - nac.getMonth();
  if (m < 0 || (m === 0 && hoy.getDate() < nac.getDate())) edad--;
  return edad;
};

// Determina tipo de dentición según edad
const tipoDenticion = (fechaNacimiento) => {
  const edad = calcEdad(fechaNacimiento);
  return edad !== null && edad < 13 ? 'nino' : 'adulto';
};

// ═══════════════════════════════════════════════════════════════════
//  RENDER: ALERTAS MÉDICAS
// ═══════════════════════════════════════════════════════════════════

const renderAlertas = (alertas) => {
  const setVal = (id, val) => { 
    const el = safeGetElement(id); 
    if (el) {
      el.textContent = val || '—';
      el.setAttribute('aria-label', `${el.previousElementSibling?.textContent?.trim() || 'Valor'}: ${val || 'No registrado'}`);
    }
  };
  
  setVal('alergias', alertas.alergias?.join(', '));
  setVal('medicamentos', alertas.medicamentos?.join(', '));
  setVal('grupoSang', alertas.grupoSanguineo);
  
  const card = safeGetElement('alertCard');
  if (card && !alertas.alergias?.length && !alertas.medicamentos?.length) {
    card.style.display = 'none';
    card.setAttribute('aria-hidden', 'true');
  }
};

// ═══════════════════════════════════════════════════════════════════
//  RENDER: HISTORIAL DE CONSULTAS
// ═══════════════════════════════════════════════════════════════════

//  — Estado de solo lectura de la línea de tiempo. Se conserva para que
// los filtros cambien la vista sin volver a consultar ni modificar la BD.
let lineaDeTiempoActual = [];

const escaparHtml = (valor) => String(valor ?? '').replace(/[&<>'"]/g, caracter => ({
  '&': '&amp;', '<': '&lt;', '>': '&gt;', "'": '&#039;', '"': '&quot;'
}[caracter]));

const etiquetaCategoria = (categoria) => ({
  nota: 'Nota clínica', odontograma: 'Odontograma', consulta: 'Cita',
  control: 'Control', documento: 'Documento'
}[categoria] || 'Evento clínico');

//  — Renderiza eventos de distintas fuentes con filtro por categoría.
// También escapa texto de BD para evitar que una observación se interprete como HTML.
const renderHistorial = (historial, filtro = 'todo') => {
  const list = safeGetElement('historialList');
  if (!list) return;

  lineaDeTiempoActual = Array.isArray(historial) ? historial : [];
  const desde = safeGetElement('timelineFrom')?.value || '';
  const hasta = safeGetElement('timelineTo')?.value || '';
  const profesional = safeGetElement('timelineProfessional')?.value || '';
  const eventos = lineaDeTiempoActual.filter(evento => (filtro === 'todo'
    || evento.categoria === filtro)
    && (!desde || String(evento.fecha).slice(0, 10) >= desde)
    && (!hasta || String(evento.fecha).slice(0, 10) <= hasta)
    && (!profesional || (evento.profesional || evento.doctor || '') === profesional));
  
  if (!eventos.length) {
    list.innerHTML = '<p style="font-size:.85rem;color:var(--text-muted);padding:12px 0;text-align:center;">No hay eventos clínicos para este filtro.</p>';
    return;
  }
  
  list.innerHTML = eventos.map(h => {
    const fecha = formatFecha(h.fecha, true);
    const desc = h.descripcion || h.procedimiento || h.diagnostico || '';
    const categoria = h.categoria || 'consulta';
    const enlaceDocumento = typeof h.enlaceDocumento === 'string' && h.enlaceDocumento.startsWith('/')
      ? `<a class="hist-link" href="${escaparHtml(h.enlaceDocumento)}" target="_blank" rel="noopener">Abrir documento</a>`
      : '';
    const verOdontograma = categoria === 'consulta' && h.citaId !== null && h.citaId !== undefined
      ? `<button type="button" class="hist-link snapshot-link" data-snapshot-date="${escaparHtml(String(h.fecha).slice(0, 10))}">Ver odontograma de esa fecha</button>`
      : '';
    const accionesNota = categoria === 'nota' && h.idNota && h.estado !== 'Anulada'
      ? `<div class="hist-note-actions"><button type="button" class="hist-note-action" data-note-edit="${Number(h.idNota)}">Editar nota</button><button type="button" class="hist-note-action hist-note-action--danger" data-note-void="${Number(h.idNota)}">Anular</button></div>`
      : '';
    return `
      <div class="hist-item" role="listitem">
        <div class="hist-bullet" aria-hidden="true">🦷</div>
        <div class="hist-body">
          <div class="hist-top">
            <span class="hist-title">${escaparHtml(h.titulo)}</span>
            <span class="hist-badge" role="status" aria-label="Estado: ${escaparHtml(h.estado)}">● ${escaparHtml(h.estado || 'Registrado')}</span>
          </div>
          <div class="hist-meta"><time datetime="${escaparHtml(h.fecha)}">${fecha}</time> · ${escaparHtml(h.profesional || h.doctor || 'Sin asignar')} · <span class="hist-category">${etiquetaCategoria(categoria)}</span></div>
          ${desc ? `<div class="hist-desc">${escaparHtml(desc)}</div>` : ''}
          ${enlaceDocumento}
          ${verOdontograma}
          ${accionesNota}
        </div>
      </div>`;
  }).join('');
};

//  — Pinta la ficha clínica lateral con los datos serializados por Razor.
// Es estrictamente informativa: no añade listeners ni operaciones de escritura.
const renderResumenPaciente = (paciente) => {
  const asignar = (id, valor) => {
    const elemento = safeGetElement(id);
    if (elemento) elemento.textContent = valor || 'No registrado';
  };

  asignar('patientDocument', [paciente.tipoDoc, paciente.documento].filter(Boolean).join(' '));
  asignar('patientGender', paciente.genero);
  asignar('patientPhone', paciente.telefono);
  asignar('patientEmail', paciente.correo);
  asignar('patientAddress', paciente.direccion);
  asignar('patientEmergency', paciente.contactoEmergencia);
  asignar('patientBackground', paciente.antecedentesMedicos);
  const cita = paciente.proximaCita;
  asignar('patientNextAppointment', cita?.fecha
    ? `${formatFecha(cita.fecha.slice(0, 10), true)}${cita.profesional ? ` · ${cita.profesional}` : ''}`
    : 'Sin cita programada');
};

//  — Rellena el formulario de historial con los datos reales del paciente y la
// última nota clínica guardada. Cuando no existe paciente seleccionado, conserva
// el estado en blanco para que el profesional pueda completar la historia desde 0.
const poblarFormularioHistoria = (datosHistoria = window.smiletrackHistoriaData || {}) => {
  const listaNotas = Array.isArray(datosHistoria.notasClinicas) ? datosHistoria.notasClinicas : [];
  const ultimaNota = listaNotas[0] || {};
  const setValue = (id, value) => {
    const input = document.getElementById(id);
    if (input) input.value = value ?? '';
  };

  const alergias = Array.isArray(datosHistoria.alergias) ? datosHistoria.alergias : [];
  const observacionesOdontograma = datosHistoria.observaciones || {};
  const textoObservacionesOdonto = Object.values(observacionesOdontograma)
    .filter(Boolean)
    .join(' • ');

  const origenEvolucion = [ultimaNota.diagnostico, ultimaNota.procedimiento]
    .filter(Boolean)
    .join(' · ');

  setValue('motivo_consulta', datosHistoria.motivoConsulta || '');
  setValue('enfermedad_actual', datosHistoria.enfermedadActual || origenEvolucion || '');
  setValue('diagnostico_principal', datosHistoria.diagnosticoPrincipalCodigo || '');
  const diagnosticoHistorico = document.getElementById('diagnosticoPrincipalHistorico');
  if (diagnosticoHistorico && !datosHistoria.diagnosticoPrincipalCodigo && datosHistoria.diagnosticoPrincipal) {
    diagnosticoHistorico.textContent = `Diagnóstico histórico sin código validado: ${datosHistoria.diagnosticoPrincipal}`;
    diagnosticoHistorico.hidden = false;
  }
  diagnosticosSecundarios.clear();
  (datosHistoria.diagnosticosSecundariosCodigos || []).forEach(codigo => {
    if (codigo) diagnosticosSecundarios.set(codigo, codigo);
  });
  renderDiagnosticosSecundarios();
  if (datosHistoria.diagnosticoPrincipalCodigo) cargarDescripcionCie10(datosHistoria.diagnosticoPrincipalCodigo);
  (datosHistoria.diagnosticosSecundariosCodigos || []).forEach(codigo => cargarDescripcionCie10(codigo));
  const secundariosHistoricos = document.getElementById('diagnosticosSecundariosHistoricos');
  if (secundariosHistoricos && datosHistoria.diagnosticoSecundario && !datosHistoria.diagnosticosSecundariosCodigos?.length) {
    secundariosHistoricos.textContent = `Diagnósticos históricos sin código validado: ${datosHistoria.diagnosticoSecundario}`;
    secundariosHistoricos.hidden = false;
  }
  const sintomasGuardados = Array.isArray(datosHistoria.sintomasSignos) ? datosHistoria.sintomasSignos : [];
  sintomasGuardados.forEach(sintoma => {
    let checkbox = Array.from(document.querySelectorAll('#sintomasSignosGrid input[type="checkbox"]'))
      .find(input => input.value.toLocaleLowerCase() === sintoma.toLocaleLowerCase());
    if (!checkbox) checkbox = agregarSintomaSigno(sintoma, false);
    if (checkbox) checkbox.checked = true;
  });
  setValue('antecedentes_medicos', datosHistoria.antecedentesMedicos || '');
  setValue('habitos', datosHistoria.habitos || '');
  setValue('alergias_form', datosHistoria.alergiasClinicas ?? (alergias.length ? alergias.join(', ') : datosHistoria.alergiasTexto || ''));
  setValue('hallazgos', datosHistoria.hallazgos || '');
  setValue('odontograma_observaciones', datosHistoria.odontogramaObservaciones || textoObservacionesOdonto || '');
  setValue('examenes_complementarios', datosHistoria.examenesComplementarios || '');
  setValue('evolucion_clinica', datosHistoria.evolucionClinica || origenEvolucion || '');
  setValue('prescripcion', datosHistoria.prescripcion || '');
  setValue('proximaCitaEstructurada', datosHistoria.proximaCitaId || '');
};

const renderDiagnosticosSecundarios = () => {
  const container = document.getElementById('diagnosticosSecundariosChips');
  if (!container) return;
  container.replaceChildren();

  diagnosticosSecundarios.forEach((descripcion, codigo) => {
    const chip = document.createElement('span');
    chip.className = 'diagnostico-chip';
    const texto = document.createElement('span');
    texto.textContent = `${codigo} — ${descripcion}`;
    const quitar = document.createElement('button');
    quitar.type = 'button';
    quitar.textContent = '×';
    quitar.setAttribute('aria-label', `Quitar diagnóstico ${codigo}`);
    quitar.addEventListener('click', () => {
      diagnosticosSecundarios.delete(codigo);
      renderDiagnosticosSecundarios();
    });
    chip.append(texto, quitar);
    container.appendChild(chip);
  });
};

const normalizarTextoCie10 = (texto) => texto.trim().normalize('NFD')
  .replace(/[\u0300-\u036f]/g, '')
  .toUpperCase();

const buscarCie10EnCache = (busqueda) => {
  const codigo = busqueda.trim().toUpperCase().replaceAll('.', '');
  const descripcion = normalizarTextoCie10(busqueda);
  return Array.from(cie10Resultados.values()).find(item =>
    item.codigo.toUpperCase().replaceAll('.', '') === codigo
      || normalizarTextoCie10(item.descripcion) === descripcion);
};

const cargarDescripcionCie10 = async (codigo) => {
  const codigoNormalizado = codigo?.trim().toUpperCase();
  if (!codigoNormalizado) return;
  const guardado = buscarCie10EnCache(codigoNormalizado);
  if (guardado) {
    mostrarDescripcionDiagnosticoPrincipal(codigoNormalizado, guardado);
    if (diagnosticosSecundarios.has(codigoNormalizado)) {
      diagnosticosSecundarios.set(guardado.codigo, guardado.descripcion);
      renderDiagnosticosSecundarios();
    }
    return guardado;
  }

  try {
    const response = await fetch(`/historia-clinica/st-odo-03-historial/cie10?busqueda=${encodeURIComponent(codigoNormalizado)}`, {
      headers: { Accept: 'application/json' }
    });
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    const resultados = await response.json();
    const resultado = resultados.find(item =>
      item.codigo.toUpperCase().replaceAll('.', '') === codigoNormalizado.replaceAll('.', '')
        || normalizarTextoCie10(item.descripcion) === normalizarTextoCie10(codigoNormalizado));
    if (!resultado) return null;
    cie10Resultados.set(codigoNormalizado, resultado);
    cie10Resultados.set(resultado.codigo.toUpperCase(), resultado);
    mostrarDescripcionDiagnosticoPrincipal(codigoNormalizado, resultado);
    if (diagnosticosSecundarios.has(codigoNormalizado)) {
      diagnosticosSecundarios.set(resultado.codigo, resultado.descripcion);
      renderDiagnosticosSecundarios();
    }
    return resultado;
  } catch (error) {
    console.error('No se pudo consultar el catálogo CIE-10:', error);
    return null;
  }
};

const initBusquedaCie10 = () => {
  const mensaje = document.getElementById('cie10CatalogMessage');
  const activeOptions = new WeakMap();
  const requestSequence = new WeakMap();

  const cerrarLista = input => {
    const dropdown = document.getElementById(input.getAttribute('aria-controls'));
    if (!dropdown) return;
    dropdown.hidden = true;
    input.setAttribute('aria-expanded', 'false');
    input.removeAttribute('aria-activedescendant');
    activeOptions.delete(input);
  };

  const seleccionar = (input, resultado) => {
    input.value = resultado.codigo;
    cie10Resultados.set(resultado.codigo.toUpperCase(), resultado);
    cerrarLista(input);
    if (input.id === 'diagnostico_principal') {
      mostrarDescripcionDiagnosticoPrincipal(resultado.codigo, resultado);
    }
  };

  const mostrarOpciones = (input, resultados) => {
    const dropdown = document.getElementById(input.getAttribute('aria-controls'));
    if (!dropdown) return;
    dropdown.replaceChildren();
    activeOptions.set(input, -1);

    if (!resultados.length) {
      const empty = document.createElement('div');
      empty.className = 'cie10-option-empty';
      empty.textContent = 'No se encontraron diagnósticos.';
      dropdown.append(empty);
    } else {
      resultados.forEach((resultado, index) => {
        const option = document.createElement('button');
        option.type = 'button';
        option.id = `${dropdown.id}-opcion-${index}`;
        option.className = 'cie10-option';
        option.setAttribute('role', 'option');
        option.setAttribute('aria-selected', 'false');
        const code = document.createElement('span');
        code.className = 'cie10-option-code';
        code.textContent = resultado.codigo;
        const description = document.createElement('span');
        description.className = 'cie10-option-description';
        description.textContent = resultado.descripcion;
        option.append(code, description);
        option.addEventListener('mousedown', event => event.preventDefault());
        option.addEventListener('click', () => seleccionar(input, resultado));
        dropdown.append(option);
      });
    }

    dropdown.hidden = false;
    input.setAttribute('aria-expanded', 'true');
  };

  const buscar = debounce(async input => {
    const termino = input.value.trim();
    const busqueda = termino.length === 0 ? 'K' : termino;
    if (busqueda.length < 2 && busqueda.toUpperCase() !== 'K') {
      cerrarLista(input);
      return;
    }
    const secuencia = (requestSequence.get(input) || 0) + 1;
    requestSequence.set(input, secuencia);

    try {
      const response = await fetch(`/historia-clinica/st-odo-03-historial/cie10?busqueda=${encodeURIComponent(busqueda)}`, {
        headers: { Accept: 'application/json' }
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      const resultados = await response.json();
      if (requestSequence.get(input) !== secuencia) return;
      resultados.forEach(resultado => cie10Resultados.set(resultado.codigo.toUpperCase(), resultado));
      const codigoPrincipal = document.getElementById('diagnostico_principal')?.value.trim().toUpperCase();
      const resultadoPrincipal = codigoPrincipal ? buscarCie10EnCache(codigoPrincipal) : null;
      if (codigoPrincipal) mostrarDescripcionDiagnosticoPrincipal(codigoPrincipal, resultadoPrincipal);
      mostrarOpciones(input, resultados);
      if (mensaje) {
        mensaje.textContent = resultados.length
          ? busqueda.toUpperCase() === 'K'
            ? 'Diagnósticos odontológicos K. Escribe para buscar en todo el catálogo CIE-10.'
            : `${resultados.length} coincidencia(s) del catálogo. Selecciona un código válido.`
          : 'Sin resultados. Verifica que el catálogo CIE-10 oficial esté cargado.';
      }
    } catch (error) {
      console.error('No se pudo buscar en el catálogo CIE-10:', error);
      if (mensaje) mensaje.textContent = 'No se pudo consultar el catálogo CIE-10.';
    }
  }, 250);

  ['diagnostico_principal', 'diagnostico_secundario_input'].forEach(id => {
    const input = document.getElementById(id);
    input?.addEventListener('input', () => buscar(input));
    input?.addEventListener('focus', () => buscar(input));
    input?.addEventListener('keydown', event => {
      const dropdown = document.getElementById(input.getAttribute('aria-controls'));
      const options = dropdown?.querySelectorAll('[role="option"]') || [];
      if (event.key === 'Escape') {
        cerrarLista(input);
      } else if (event.key === 'ArrowDown' && !dropdown?.hidden && options.length) {
        event.preventDefault();
        const next = Math.min((activeOptions.get(input) ?? -1) + 1, options.length - 1);
        activeOptions.set(input, next);
        options.forEach((option, index) => option.setAttribute('aria-selected', String(index === next)));
        input.setAttribute('aria-activedescendant', options[next].id);
        options[next].scrollIntoView({ block: 'nearest' });
      } else if (event.key === 'ArrowUp' && !dropdown?.hidden && options.length) {
        event.preventDefault();
        const previous = Math.max((activeOptions.get(input) ?? options.length) - 1, 0);
        activeOptions.set(input, previous);
        options.forEach((option, index) => option.setAttribute('aria-selected', String(index === previous)));
        input.setAttribute('aria-activedescendant', options[previous].id);
        options[previous].scrollIntoView({ block: 'nearest' });
      } else if (event.key === 'Enter' && !dropdown?.hidden && (activeOptions.get(input) ?? -1) >= 0) {
        event.preventDefault();
        options[activeOptions.get(input)].click();
      }
    });
  });

  document.addEventListener('click', event => {
    ['diagnostico_principal', 'diagnostico_secundario_input'].forEach(id => {
      const input = document.getElementById(id);
      const dropdown = input && document.getElementById(input.getAttribute('aria-controls'));
      if (input && dropdown && !input.closest('.cie10-autocomplete')?.contains(event.target)) cerrarLista(input);
    });
  });
  document.getElementById('diagnostico_principal')?.addEventListener('change', () => {
    const codigo = document.getElementById('diagnostico_principal')?.value.trim().toUpperCase();
    const resultado = codigo ? buscarCie10EnCache(codigo) : null;
    mostrarDescripcionDiagnosticoPrincipal(codigo, resultado);
  });

  const agregar = async () => {
    const input = document.getElementById('diagnostico_secundario_input');
    const codigo = input?.value.trim().toUpperCase();
    if (!codigo) return;
    const resultado = await cargarDescripcionCie10(codigo);
    if (!resultado) {
      if (mensaje) mensaje.textContent = 'El código no aparece en el catálogo CIE-10 cargado.';
      input?.focus();
      return;
    }
    diagnosticosSecundarios.set(resultado.codigo, resultado.descripcion);
    input.value = '';
    renderDiagnosticosSecundarios();
  };

  document.getElementById('btnAgregarDiagnosticoSecundario')?.addEventListener('click', agregar);
  document.getElementById('diagnostico_secundario_input')?.addEventListener('keydown', event => {
    if (event.key === 'Enter' && (activeOptions.get(event.currentTarget) ?? -1) < 0) {
      event.preventDefault();
      agregar();
    }
  });
};

const mostrarDescripcionDiagnosticoPrincipal = (codigo, resultado) => {
  const descripcion = document.getElementById('diagnosticoPrincipalDescripcion');
  const codigoSinPuntos = codigo?.replaceAll('.', '');
  if (descripcion) {
    descripcion.textContent = resultado && resultado.codigo.toUpperCase().replaceAll('.', '') === codigoSinPuntos
      ? resultado.descripcion
      : '';
  }
};

const obtenerDiagnosticoPrincipalTexto = () => {
  const codigo = document.getElementById('diagnostico_principal')?.value.trim().toUpperCase() || '';
  if (!codigo) return '';
  const resultado = buscarCie10EnCache(codigo);
  return resultado ? `${resultado.codigo} — ${resultado.descripcion}` : codigo;
};

const agregarSintomaSigno = (texto, marcado = true) => {
  const grid = document.getElementById('sintomasSignosGrid');
  const nombre = texto.trim();
  if (!grid || !nombre) return null;

  const existente = Array.from(grid.querySelectorAll('input[type="checkbox"]'))
    .find(input => input.value.toLocaleLowerCase() === nombre.toLocaleLowerCase());
  if (existente) {
    existente.checked = marcado || existente.checked;
    return existente;
  }

  const label = document.createElement('label');
  label.className = 'check-option';
  const checkbox = document.createElement('input');
  checkbox.type = 'checkbox';
  checkbox.value = nombre;
  checkbox.checked = marcado;
  const span = document.createElement('span');
  span.textContent = nombre;
  label.append(checkbox, span);
  grid.append(label);
  return checkbox;
};

const renderPacienteInfoShell = (paciente) => {
  const card = document.querySelector('.patient-summary-card');
  if (!card) return;

  if (!paciente || !paciente.id) {
    card.classList.add('empty-patient-card');
    card.innerHTML = `
      <div class="patient-summary-inner">
        <div class="patient-info-block empty-state-block">
          <div class="patient-avatar empty-avatar">—</div>
          <div class="patient-meta">
            <div class="patient-title-row empty-title-row">
              <h2>Paciente no seleccionado</h2>
            </div>
            <div class="patient-details-row empty-details-row">
              <span><strong>Documento:</strong> <span class="mono placeholder-line">&nbsp;</span></span>
              <span><strong>Edad:</strong> <span class="placeholder-line">&nbsp;</span></span>
              <span><strong>Sexo:</strong> <span class="placeholder-line">&nbsp;</span></span>
              <span><strong>Grupo:</strong> <span class="placeholder-line">&nbsp;</span></span>
              <span><strong>Teléfono:</strong> <span class="placeholder-line">&nbsp;</span></span>
              <span><strong>Email:</strong> <span class="placeholder-line">&nbsp;</span></span>
            </div>
          </div>
        </div>
      </div>`;
    return;
  }

  const fechaNacimiento = paciente.fechaNacimiento ? new Date(paciente.fechaNacimiento) : null;
  const edad = fechaNacimiento && !Number.isNaN(fechaNacimiento.getTime()) ? `${calcEdad(paciente.fechaNacimiento)} años` : 'No registrada';

  card.classList.remove('empty-patient-card');
  card.innerHTML = `
    <div class="patient-summary-inner">
      <div class="patient-info-block">
        <div class="patient-avatar">${escaparHtml((paciente.nombre || 'P').charAt(0).toUpperCase())}</div>
        <div class="patient-meta">
          <div class="patient-title-row">
            <h2>${escaparHtml(paciente.nombre || 'Paciente')}</h2>
            <span class="status-pill">${escaparHtml(paciente.grupoSanguineo || 'N/D')}</span>
          </div>
          <div class="patient-details-row">
            <span><strong>Documento:</strong> ${escaparHtml([paciente.tipoDoc, paciente.documento].filter(Boolean).join(' ') || 'No registrado')}</span>
            <span><strong>Edad:</strong> ${escaparHtml(edad)}</span>
            <span><strong>Sexo:</strong> ${escaparHtml(paciente.genero || 'No registrado')}</span>
            <span><strong>Grupo:</strong> ${escaparHtml(paciente.grupoSanguineo || 'N/D')}</span>
            <span><strong>Teléfono:</strong> ${escaparHtml(paciente.telefono || 'No registrado')}</span>
            <span><strong>Email:</strong> ${escaparHtml(paciente.correo || 'No registrado')}</span>
          </div>
        </div>
      </div>
    </div>`;
};

//  — Activa filtros locales para consulta rápida de notas, citas,
// odontograma y documentos, sin recargar ni alterar el historial guardado.
const initFiltrosLineaDeTiempo = () => {
  const contenedor = safeGetElement('timelineFilters');
  if (!contenedor) return;

  let filtroActual = 'todo';
  contenedor.addEventListener('click', event => {
    const boton = event.target.closest('[data-filter]');
    if (!boton) return;
    contenedor.querySelectorAll('[data-filter]').forEach(item => item.classList.toggle('active', item === boton));
    filtroActual = boton.dataset.filter || 'todo';
    renderHistorial(lineaDeTiempoActual, filtroActual);
  });

  ['timelineFrom', 'timelineTo', 'timelineProfessional'].forEach(id => {
    safeGetElement(id)?.addEventListener('change', () => renderHistorial(lineaDeTiempoActual, filtroActual));
  });
};

const initObservacionesCita = async () => {
  const data = window.smiletrackHistoriaData || {};
  const citaId = data.citaId || Number(new URLSearchParams(window.location.search).get('citaId'));
  if (!data.pacienteId || !citaId) return;

  try {
    const query = new URLSearchParams({ pacienteId: data.pacienteId, citaId });
    const response = await fetch(`/historia-clinica/st-odo-03-historial/observaciones-cita?${query}`);
    const result = await response.json();
    if (!response.ok || !result.success) throw new Error(result.message || 'No se pudieron cargar las observaciones de la cita.');

    const panel = safeGetElement('observacionesCitaPanel');
    const list = safeGetElement('observacionesCitaList');
    if (!panel || !list || !result.registros.length) return;
    list.innerHTML = result.registros.map(registro =>
      `<li><strong>${escaparHtml(registro.numeroFdi)} — ${escaparHtml(registro.estado)}</strong>${registro.observacion ? ` · ${escaparHtml(registro.observacion)}` : ''}</li>`
    ).join('');
    panel.hidden = false;

    const procedure = safeGetElement('evolucion_clinica');
    if (procedure && !procedure.value.trim()) {
      procedure.value = result.registros
        .map(registro => `${registro.numeroFdi} — ${registro.estado}${registro.observacion ? ` · ${registro.observacion}` : ''}`)
        .join('\n');
    }
  } catch (error) {
    showToast(error.message || 'No se pudieron cargar las observaciones de la cita.', 'error');
  }
};

const initFinalizarConsulta = () => {
  const button = safeGetElement('btnFinalizarConsulta');
  if (!button) return;

  button.addEventListener('click', async () => {
    const data = window.smiletrackHistoriaData || {};
    const citaId = data.citaId || Number(new URLSearchParams(window.location.search).get('citaId'));
    if (!data.pacienteId || !citaId) {
      showToast('Abre el historial desde una cita para finalizar la consulta.', 'warning');
      return;
    }

    const value = id => safeGetElement(id)?.value?.trim() || '';
    const diagnostico = obtenerDiagnosticoPrincipalTexto();
    const procedimiento = value('evolucion_clinica') || value('odontograma_observaciones');
    let odontograma = {};
    try {
      odontograma = typeof data.estadoPersistido === 'string'
        ? JSON.parse(data.estadoPersistido || '{}')
        : (data.estadoPersistido || {});
    } catch {
      odontograma = {};
    }

    button.disabled = true;
    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
    try {
      const response = await fetch('/historia-clinica/st-odo-03-historial/finalizar-consulta', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          ...(token ? { 'X-CSRF-TOKEN': token } : {})
        },
        body: JSON.stringify({
          pacienteId: data.pacienteId,
          citaId,
          nota: { diagnostico, procedimiento },
          registros: odontograma.registros || {},
          mapeoFDI: odontograma.mapeoFDI || {}
        })
      });
      const result = await response.json();
      if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo finalizar la consulta.');
      button.textContent = 'Consulta finalizada';
      showToast(result.message, 'success');
    } catch (error) {
      showToast(error.message || 'No se pudo finalizar la consulta.', 'error');
      button.disabled = false;
    }
  });
};

let odontogramaEstadoFecha = { tratamientos: {}, observaciones: {} };
let odontogramaMapeoFDI = {};
let odontograma3dApi = null;
let odontograma3dIniciando = false;

const mostrarEstadoDiente = numeroFdi => {
  const status = safeGetElement('historyToothStatus');
  if (!status) return;
  if (!numeroFdi) {
    status.textContent = 'Pasa sobre un diente para consultar su estado en la fecha seleccionada.';
    return;
  }

  const key = odontogramaEstadoFecha.tratamientos[numeroFdi];
  const etiquetas = {
    caries: 'Caries', endodoncia: 'Endodoncia', sellante: 'Sellante',
    ausente: 'Ausente', placa: 'Placa', sano: 'Sano', corona: 'Corona',
    restauracion: 'Restauración'
  };
  const estado = etiquetas[key] || 'Sin estado registrado';
  const observacion = odontogramaEstadoFecha.observaciones[numeroFdi];
  status.textContent = `Diente ${numeroFdi}: ${estado}${observacion ? ` · ${observacion}` : ''}`;
};

const renderOdontogramaActual = () => {
  const paciente = historiaStorage.load().paciente;
  odontogramaEstadoFecha = {
    tratamientos: paciente.odontograma,
    observaciones: paciente.observaciones
  };
  odontogramaMapeoFDI = paciente.mapeoFDI;
  mostrarEstadoDiente(null);
  renderOdontogramaMini();
};

const renderOdontogramaMini = () => {
  const iframe = safeGetElement('historyOdontogramFrame');
  if (!iframe || odontograma3dApi || odontograma3dIniciando) return;
  const config = window.SmileTrackOdontograma3DConfig;
  if (!window.Sketchfab || !config?.modelId || !config?.apiVersion) {
    mostrarErrorOdontograma3D('No se pudo iniciar Sketchfab. Recarga la página para intentarlo de nuevo.');
    console.error('Falta la API de Sketchfab o su configuración para el odontograma 3D.');
    return;
  }

  odontograma3dIniciando = true;
  mostrarCargaOdontograma3D();
  const client = new Sketchfab(config.apiVersion, iframe);
  client.init(config.modelId, {
    ui_infos: 0,
    ui_watermark: 0,
    ui_controls: 1,
    ui_help: 0,
    ui_settings: 0,
    ui_vr: 0,
    ui_fullscreen: 0,
    ui_annotations: 0,
    ui_stop: 0,
    success: api => {
      odontograma3dApi = api;
      api.start();
      api.addEventListener('viewerready', () => {
        ocultarCargaOdontograma3D();
        api.getNodeMap((error, nodes) => {
          if (error) {
            console.error('No se pudo obtener el mapa de nodos del mini odontograma:', error);
            return;
          }

          Object.values(nodes || {}).forEach(node => {
            const nombre = (node?.name || '').toLowerCase();
            if (
              node?.instanceID != null &&
              (nombre.includes('screw') || nombre.includes('implant') || nombre.includes('metal'))
            ) {
              api.hide(node.instanceID);
            }
          });
        });
        api.addEventListener('click', info => {
          if (info?.instanceID == null) return;
          const numeroFdi = odontogramaMapeoFDI[info.instanceID];
          if (numeroFdi) cargarEvolucionDiente(numeroFdi);
        }, { pick: 'fast' });
        api.addEventListener('nodeMouseEnter', node => {
          if (node?.instanceID == null) return;
          const numeroFdi = odontogramaMapeoFDI[node.instanceID];
          if (numeroFdi) mostrarEstadoDiente(numeroFdi);
        }, { pick: 'fast' });
        api.addEventListener('nodeMouseLeave', () => mostrarEstadoDiente(null), { pick: 'fast' });
      });
    },
    error: error => {
      odontograma3dApi = null;
      odontograma3dIniciando = false;
      mostrarErrorOdontograma3D('No se pudo cargar el modelo 3D. Verifica tu conexión e inténtalo de nuevo.');
      console.error('Error al cargar Sketchfab en el historial clínico:', error);
    }
  });
};

const cargarOdontogramaHasta = async fecha => {
  const pacienteId = window.smiletrackHistoriaData?.pacienteId;
  if (!pacienteId || !fecha) return;

  const aviso = safeGetElement('odontogramaSnapshotNotice');
  try {
    const query = new URLSearchParams({ pacienteId, hasta: fecha });
    const response = await fetch(`/historia-clinica/st-odo-03-historial/odontograma?${query}`);
    const result = await response.json();
    if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo consultar el odontograma.');

    const tratamientos = {};
    const observaciones = {};
    result.registros.forEach(registro => {
      tratamientos[registro.numeroFdi] = registro.estado;
      if (registro.observacion) observaciones[registro.numeroFdi] = registro.observacion;
    });
    odontogramaEstadoFecha = { tratamientos, observaciones };
    odontogramaMapeoFDI = result.mapeoFDI || {};
    mostrarEstadoDiente(null);
    renderOdontogramaMini();
    if (aviso) {
      aviso.hidden = false;
      aviso.textContent = `Estás viendo el estado al ${formatFecha(fecha, true)}.`;
    }
    const volver = safeGetElement('btnVolverHoy');
    if (volver) volver.hidden = false;
    setFormularioHistorico(true);
  } catch (error) {
    showToast(error.message || 'No se pudo consultar el odontograma.', 'error');
  }
};

const mostrarCargaOdontograma3D = () => {
  const loading = safeGetElement('historyOdontogramLoading');
  const error = safeGetElement('historyOdontogramError');
  if (loading) loading.hidden = false;
  if (error) error.hidden = true;
};

const ocultarCargaOdontograma3D = () => {
  const loading = safeGetElement('historyOdontogramLoading');
  const error = safeGetElement('historyOdontogramError');
  if (loading) loading.hidden = true;
  if (error) error.hidden = true;
};

const mostrarErrorOdontograma3D = message => {
  const loading = safeGetElement('historyOdontogramLoading');
  const error = safeGetElement('historyOdontogramError');
  const errorMessage = safeGetElement('historyOdontogramErrorMessage');
  if (loading) loading.hidden = true;
  if (errorMessage) errorMessage.textContent = message;
  if (error) error.hidden = false;
};

const setFormularioHistorico = historico => {
  const form = safeGetElement('historia-clinica-form');
  if (!form) return;
  form.querySelectorAll('input, textarea, select, button').forEach(element => {
    if (historico) {
      element.dataset.disabledBeforeSnapshot = String(element.disabled);
      element.disabled = true;
    } else {
      element.disabled = element.dataset.disabledBeforeSnapshot === 'true';
      delete element.dataset.disabledBeforeSnapshot;
    }
  });
};

const cargarEvolucionDiente = async numeroFdi => {
  const pacienteId = window.smiletrackHistoriaData?.pacienteId;
  if (!pacienteId) return;

  const dialog = safeGetElement('toothHistoryDialog');
  const title = safeGetElement('toothHistoryTitle');
  const records = safeGetElement('toothHistoryRecords');
  if (!dialog || !records) return;
  title.textContent = `Evolución del diente ${numeroFdi}`;
  records.textContent = 'Cargando historial…';
  dialog.showModal();

  try {
    const query = new URLSearchParams({ pacienteId, numerofdi: numeroFdi });
    const response = await fetch(`/historia-clinica/st-odo-04-odontograma/diente-info?${query}`);
    const result = await response.json();
    if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo consultar el historial del diente.');
    records.innerHTML = result.registros.length
      ? result.registros.map(registro => `<article class="tooth-history-item"><strong>${escaparHtml(registro.estado)}</strong><time>${escaparHtml(registro.fecha)}</time><p>${escaparHtml(registro.observacion || 'Sin observaciones')}</p><small>${escaparHtml(registro.profesional)}</small></article>`).join('')
      : '<p>No hay cambios registrados para este diente.</p>';
  } catch (error) {
    records.textContent = error.message || 'No se pudo consultar el historial del diente.';
  }
};

const initAccionesOdontogramaHistorial = () => {
  safeGetElement('retryHistoryOdontogram')?.addEventListener('click', () => {
    odontograma3dIniciando = false;
    renderOdontogramaMini();
  });
  safeGetElement('historialList')?.addEventListener('click', event => {
    const editButton = event.target.closest('[data-note-edit]');
    const voidButton = event.target.closest('[data-note-void]');
    if (editButton) {
      const nota = lineaDeTiempoActual.find(item => Number(item.idNota) === Number(editButton.dataset.noteEdit));
      if (nota) abrirEditorNota(nota);
      return;
    }
    if (voidButton) {
      anularNotaClinica(Number(voidButton.dataset.noteVoid));
      return;
    }
    const button = event.target.closest('[data-snapshot-date]');
    if (button) cargarOdontogramaHasta(button.dataset.snapshotDate);
  });
  safeGetElement('btnVolverHoy')?.addEventListener('click', () => {
    renderOdontogramaActual();
    setFormularioHistorico(false);
    const aviso = safeGetElement('odontogramaSnapshotNotice');
    if (aviso) aviso.hidden = true;
    safeGetElement('btnVolverHoy').hidden = true;
  });
};

let notaEditando = null;

const abrirEditorNota = (nota) => {
  notaEditando = Number(nota.idNota);
  safeGetElement('editNoteDiagnosis').value = nota.diagnostico || '';
  safeGetElement('editNoteProcedure').value = nota.procedimiento || '';
  safeGetElement('editNoteNextAppointment').value = nota.proximaCita || '';
  safeGetElement('editClinicalNoteDialog')?.showModal();
};

const actualizarNotaEnMemoria = (notaId, valores, estado = 'Realizado') => {
  const actualizar = lista => (lista || []).forEach(nota => {
    if (Number(nota.idNota) !== notaId) return;
    if (Object.keys(valores).length) {
      Object.assign(nota, valores, {
        titulo: valores.procedimiento || valores.diagnostico || 'Nota clínica',
        descripcion: [valores.diagnostico, valores.procedimiento].filter(Boolean).join(' · ')
      });
    }
    nota.estado = estado;
  });
  actualizar(lineaDeTiempoActual);
  actualizar(window.smiletrackHistoriaData?.lineaDeTiempo);
  actualizar(window.smiletrackHistoriaData?.notasClinicas);
};

const initAccionesNotas = () => {
  const dialog = safeGetElement('editClinicalNoteDialog');
  const form = safeGetElement('editClinicalNoteForm');
  const cerrar = () => { if (dialog?.open) dialog.close(); notaEditando = null; };
  safeGetElement('closeClinicalNoteDialog')?.addEventListener('click', cerrar);
  safeGetElement('cancelClinicalNoteEdit')?.addEventListener('click', cerrar);

  form?.addEventListener('submit', async event => {
    event.preventDefault();
    if (!notaEditando) return;
    const data = window.smiletrackHistoriaData || {};
    const valores = {
      diagnostico: safeGetElement('editNoteDiagnosis')?.value.trim() || '',
      procedimiento: safeGetElement('editNoteProcedure')?.value.trim() || '',
      proximaCita: safeGetElement('editNoteNextAppointment')?.value.trim() || ''
    };
    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
    const saveButton = safeGetElement('saveClinicalNoteEdit');
    if (saveButton) saveButton.disabled = true;
    try {
      const response = await fetch('/historia-clinica/st-odo-03-historial/actualizar-nota', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', ...(token ? { 'X-CSRF-TOKEN': token } : {}) },
        body: JSON.stringify({ pacienteId: data.pacienteId, notaId: notaEditando, ...valores })
      });
      const result = await response.json();
      if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo actualizar la nota.');
      actualizarNotaEnMemoria(notaEditando, valores);
      cerrar();
      renderHistorial(lineaDeTiempoActual);
      showToast('Nota clínica actualizada.', 'success');
    } catch (error) {
      showToast(error.message || 'No se pudo actualizar la nota.', 'error');
    } finally {
      if (saveButton) saveButton.disabled = false;
    }
  });
};

const anularNotaClinica = async notaId => {
  if (!window.confirm('¿Anular esta nota clínica? Se conservará en la historia con estado Anulada.')) return;
  const data = window.smiletrackHistoriaData || {};
  const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
  try {
    const response = await fetch('/historia-clinica/st-odo-03-historial/anular-nota', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', ...(token ? { 'X-CSRF-TOKEN': token } : {}) },
      body: JSON.stringify({ pacienteId: data.pacienteId, notaId })
    });
    const result = await response.json();
    if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo anular la nota.');
    actualizarNotaEnMemoria(notaId, {}, 'Anulada');
    renderHistorial(lineaDeTiempoActual);
    showToast('Nota clínica anulada.', 'success');
  } catch (error) {
    showToast(error.message || 'No se pudo anular la nota.', 'error');
  }
};

// ═══════════════════════════════════════════════════════════════════
//  ODONTOGRAMA — Configuración y dibujo (solo lectura)
// ═══════════════════════════════════════════════════════════════════

const ESTADOS_ODO = [
  { key:'caries', label:'Caries', color:'#ef4444', tipo:'dot' },
  { key:'endodoncia', label:'Endodoncia', color:'#3b82f6', tipo:'bar' },
  { key:'sellante', label:'Sellante', color:'#f59e0b', tipo:'dot' },
  { key:'ausente', label:'Ausente', color:'#94a3b8', tipo:'x' },
  { key:'placa', label:'Placa', color:'#22c55e', tipo:'bar' },
  { key:'sano', label:'Sano', color:'#06b6d4', tipo:'dot' },
  { key:'corona', label:'Corona', color:'#a855f7', tipo:'dot' },
  { key:'restauracion', label:'Restauración', color:'#10b981', tipo:'bar' },
];

const ODO_CONFIG = {
  adulto: {
    TW: 28, TH: 36,
    groups: [
      { rows: [
          { label:'SUPERIOR IZQUIERDO (18-11)', nums:[18,17,16,15,14,13,12,11] },
          { label:'SUPERIOR DERECHO (21-28)', nums:[21,22,23,24,25,26,27,28] },
      ]},
      { rows: [
          { label:'INFERIOR IZQUIERDO (38-31)', nums:[38,37,36,35,34,33,32,31] },
          { label:'INFERIOR DERECHO (41-48)', nums:[41,42,43,44,45,46,47,48] },
      ]},
    ],
  },
  nino: {
    TW: 32, TH: 40,
    groups: [
      { rows: [
          { label:'SUPERIOR IZQUIERDO (55-51)', nums:[55,54,53,52,51] },
          { label:'SUPERIOR DERECHO (61-65)', nums:[61,62,63,64,65] },
      ]},
      { rows: [
          { label:'INFERIOR IZQUIERDO (85-81)', nums:[85,84,83,82,81] },
          { label:'INFERIOR DERECHO (71-75)', nums:[71,72,73,74,75] },
      ]},
    ],
  },
};

const isMolar = (n) => { const d = n%10; return d>=6 && d<=8; };
const isPremolar = (n) => { const d = n%10; return d===4 || d===5; };
const isCanine = (n) => n%10===3;

const rrPath = (ctx,x,y,w,h,r) => {
  ctx.beginPath();
  ctx.moveTo(x+r,y); ctx.lineTo(x+w-r,y);
  ctx.quadraticCurveTo(x+w,y, x+w,y+r);
  ctx.lineTo(x+w,y+h-r);
  ctx.quadraticCurveTo(x+w,y+h, x+w-r,y+h);
  ctx.lineTo(x+r,y+h);
  ctx.quadraticCurveTo(x,y+h, x,y+h-r);
  ctx.lineTo(x,y+r);
  ctx.quadraticCurveTo(x,y, x+r,y);
  ctx.closePath();
};

const applyTooth = (ctx, lw=1) => {
  ctx.fillStyle='rgba(0,18,42,.9)'; ctx.fill();
  ctx.strokeStyle='rgba(0,160,220,.6)'; ctx.lineWidth=lw; ctx.stroke();
};

const drawMolar = (ctx,ox,oy,tw,th) => {
  rrPath(ctx,ox,oy,tw,th,4); applyTooth(ctx);
  ctx.strokeStyle='rgba(0,180,255,.18)'; ctx.lineWidth=.5;
  const cx=ox+tw/2, cy=oy+th/2-2;
  ctx.beginPath(); ctx.moveTo(cx-4,cy-2); ctx.lineTo(cx+4,cy-2); ctx.stroke();
  ctx.beginPath(); ctx.moveTo(cx,cy-5); ctx.lineTo(cx,cy+3); ctx.stroke();
};

const drawPremolar = (ctx,ox,oy,tw,th) => {
  rrPath(ctx,ox,oy,tw,th,4); applyTooth(ctx);
  ctx.strokeStyle='rgba(0,180,255,.15)'; ctx.lineWidth=.5;
  const cx=ox+tw/2, cy=oy+th/2-2;
  ctx.beginPath(); ctx.moveTo(cx,cy-4); ctx.lineTo(cx,cy+3); ctx.stroke();
};

const drawCanine = (ctx,ox,oy,tw,th) => {
  const cx=ox+tw/2;
  ctx.beginPath();
  ctx.moveTo(ox+3,oy); ctx.lineTo(ox+tw-3,oy);
  ctx.quadraticCurveTo(ox+tw,oy,ox+tw,oy+3);
  ctx.lineTo(ox+tw,oy+th-8);
  ctx.quadraticCurveTo(ox+tw-1,oy+th+2,cx,oy+th+2);
  ctx.quadraticCurveTo(ox+1,oy+th+2,ox,oy+th-8);
  ctx.lineTo(ox,oy+3); ctx.quadraticCurveTo(ox,oy,ox+3,oy); ctx.closePath();
  applyTooth(ctx);
};

const drawIncisor = (ctx,ox,oy,tw,th) => {
  const cx=ox+tw/2;
  ctx.beginPath();
  ctx.moveTo(ox+2,oy); ctx.lineTo(ox+tw-2,oy);
  ctx.quadraticCurveTo(ox+tw,oy,ox+tw,oy+2);
  ctx.lineTo(ox+tw,oy+th-4);
  ctx.quadraticCurveTo(ox+tw-.5,oy+th,cx,oy+th);
  ctx.quadraticCurveTo(ox+.5,oy+th,ox,oy+th-4);
  ctx.lineTo(ox,oy+2); ctx.quadraticCurveTo(ox,oy,ox+2,oy); ctx.closePath();
  applyTooth(ctx);
};

const drawTooth = (canvas, num, tratamientos, obs) => {
  const ctx = canvas.getContext('2d');
  const W = canvas.width, H = canvas.height;
  ctx.clearRect(0,0,W,H);
  const pad=3, tw=W-pad*2, th=H-pad*2-8, ox=pad, oy=pad+2;

  if (isMolar(num)) drawMolar(ctx,ox,oy,tw,th);
  else if (isPremolar(num)) drawPremolar(ctx,ox,oy,tw,th);
  else if (isCanine(num)) drawCanine(ctx,ox,oy,tw,th);
  else drawIncisor(ctx,ox,oy,tw,th);

  const eKey = tratamientos[num];
  if (eKey) {
    const e = ESTADOS_ODO.find(x => x.key === eKey);
    if (e) {
      const cx = W/2, cy = oy+6;
      ctx.shadowColor = e.color; ctx.shadowBlur = 8;
      if (e.tipo === 'dot') {
        ctx.beginPath(); ctx.arc(cx,cy,3.5,0,2*Math.PI);
        ctx.fillStyle = e.color; ctx.fill();
      } else if (e.tipo === 'bar') {
        ctx.fillStyle = e.color;
        ctx.beginPath(); rrPath(ctx,cx-5,cy-2,10,3,1.5); ctx.fill();
      } else {
        ctx.strokeStyle = e.color; ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.moveTo(cx-4,cy-4); ctx.lineTo(cx+4,cy+4);
        ctx.moveTo(cx+4,cy-4); ctx.lineTo(cx-4,cy+4);
        ctx.stroke();
      }
      ctx.shadowBlur = 0;
    }
  }

  ctx.font = 'bold 7px sans-serif';
  ctx.fillStyle = 'rgba(0,200,255,.75)';
  ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
  ctx.fillText(num, W/2, oy+th-4);

  const e = ESTADOS_ODO.find(x => x.key === eKey);
  canvas.title = `Diente ${num}${e ? ' — '+e.label : ''}${obs ? '\n'+obs : ''}`;
};

const renderOdontograma = (dto) => {
  const host = safeGetElement('odontogramaHost');
  if (!host) return;

  const cfg = ODO_CONFIG[dto.tipo] || ODO_CONFIG.adulto;

  // Keyframe scan
  if (!document.getElementById('_scan_kf')) {
    const st = document.createElement('style');
    st.id = '_scan_kf';
    st.textContent = '@keyframes scan{0%{transform:translateY(0)}100%{transform:translateY(500px)}}';
    document.head.appendChild(st);
  }

  const hw = document.createElement('div');
  hw.style.cssText = 'background:#030d1a;border-radius:12px;padding:14px 12px;font-family:sans-serif;position:relative;overflow:hidden;width:100%;';

  // Scan line
  const sl = document.createElement('div');
  sl.style.cssText = 'position:absolute;left:0;right:0;height:1px;top:0;z-index:1;pointer-events:none;background:linear-gradient(90deg,transparent,rgba(0,200,255,.22),transparent);animation:scan 3s linear infinite;';
  hw.appendChild(sl);

  // Header
  const hdr = document.createElement('div');
  hdr.style.cssText = 'display:flex;justify-content:space-between;align-items:center;margin-bottom:12px;position:relative;z-index:2;';
  hdr.innerHTML = `
    <div>
      <div style="font-size:11px;font-weight:600;color:#00d4ff;letter-spacing:.08em;text-transform:uppercase">SmileTrack — Odontograma</div>
      <div style="font-size:9px;color:rgba(0,212,255,.45);margin-top:2px">${dto.nombrePaciente} · ${dto.tipo==='adulto'?'Dentición permanente':'Dentición temporal (niño)'}</div>
    </div>
    <div style="font-size:9px;padding:3px 10px;border-radius:20px;border:1px solid rgba(0,212,255,.3);color:rgba(0,212,255,.7);background:rgba(0,212,255,.07);">
      🦷 ${dto.tipo==='adulto'?'Adulto':'Niño'}
    </div>`;
  hw.appendChild(hdr);

  // Grupos de dientes
  cfg.groups.forEach((g,gi) => {
    const labRow = document.createElement('div');
    labRow.style.cssText = 'display:flex;justify-content:center;gap:4px;margin-bottom:3px;position:relative;z-index:2;';
    g.rows.forEach(r => {
      const sp = document.createElement('span');
      sp.style.cssText = 'font-size:7px;color:rgba(0,212,255,.35);letter-spacing:.04em;text-transform:uppercase;flex:1;text-align:center;';
      sp.textContent = r.label;
      labRow.appendChild(sp);
    });
    hw.appendChild(labRow);

    const rowDiv = document.createElement('div');
    rowDiv.style.cssText = 'display:flex;justify-content:center;align-items:stretch;gap:2px;position:relative;z-index:2;margin-bottom:8px;';

    g.rows.forEach((r,ri) => {
      const half = document.createElement('div');
      half.style.cssText = 'display:flex;gap:2px;';
      r.nums.forEach(num => {
        const cv = document.createElement('canvas');
        cv.width = cfg.TW; cv.height = cfg.TH;
        cv.dataset.numeroFdi = num;
        cv.setAttribute('role', 'button');
        cv.setAttribute('tabindex', '0');
        cv.setAttribute('aria-label', `Ver evolución del diente ${num}`);
        cv.style.cssText = 'display:block;border-radius:3px;cursor:pointer;';
        drawTooth(cv, num, dto.tratamientos, dto.observaciones[num]||null);
        half.appendChild(cv);
      });
      rowDiv.appendChild(half);
      if (ri === 0) {
        const mid = document.createElement('div');
        mid.style.cssText = 'width:1px;background:rgba(0,212,255,.2);align-self:stretch;flex-shrink:0;margin:0 3px;border-radius:1px;';
        rowDiv.appendChild(mid);
      }
    });
    hw.appendChild(rowDiv);

    if (gi === 0) {
      const sep = document.createElement('div');
      sep.style.cssText = 'height:7px;border-top:1px dashed rgba(0,212,255,.12);margin:0 0 10px;position:relative;z-index:2;';
      hw.appendChild(sep);
    }
  });

  // Leyenda
  const leg = document.createElement('div');
  leg.style.cssText = 'display:flex;flex-wrap:wrap;gap:6px;justify-content:center;margin-top:10px;position:relative;z-index:2;';
  ESTADOS_ODO.forEach(e => {
    const item = document.createElement('div');
    item.style.cssText = 'display:flex;align-items:center;gap:3px;font-size:9px;color:rgba(180,220,255,.55);';
    const ic = e.tipo==='dot'
      ? `<span style="width:7px;height:7px;border-radius:50%;background:${e.color};display:inline-block;"></span>`
      : e.tipo==='bar'
        ? `<span style="width:11px;height:3px;border-radius:2px;background:${e.color};display:inline-block;"></span>`
        : `<span style="font-size:10px;color:${e.color};">✕</span>`;
    item.innerHTML = `${ic} ${e.label}`;
    leg.appendChild(item);
  });
  hw.appendChild(leg);

  // Nota readonly
  const note = document.createElement('div');
  note.style.cssText = 'text-align:center;font-size:9px;color:rgba(0,212,255,.3);margin-top:10px;letter-spacing:.04em;position:relative;z-index:2;';
  note.textContent = '⚠ Solo lectura — edición desde el módulo Odontograma';
  hw.appendChild(note);

  host.innerHTML = '';
  host.appendChild(hw);
};

// ═══════════════════════════════════════════════════════════════════
//  INICIALIZACIÓN DE COMPONENTES
// ═══════════════════════════════════════════════════════════════════

// Inicializa sidebar móvil con gestión de foco y ARIA
const initSidebar = () => {
  const hamburger = safeGetElement('hamburger');
  const sidebar = safeGetElement('sidebar');
  const overlay = safeGetElement('overlay');

  if (!hamburger || !sidebar || !overlay) return;

  const toggleMenu = (show) => {
    sidebar.classList.toggle('open', show);
    overlay.classList.toggle('open', show);
    hamburger.setAttribute('aria-expanded', show);
    overlay.setAttribute('aria-hidden', !show);
    
    if (show) {
      const firstLink = sidebar.querySelector('.nav-item');
      if (firstLink) firstLink.focus();
    } else {
      hamburger.focus();
    }
  };

  hamburger.addEventListener('click', () => toggleMenu(true));
  overlay.addEventListener('click', () => toggleMenu(false));

  sidebar.querySelectorAll('.nav-item').forEach(item => {
    item.addEventListener('click', (e) => {
      if (window.innerWidth <= 680) toggleMenu(false);
    });
  });

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && sidebar.classList.contains('open')) {
      e.preventDefault();
      toggleMenu(false);
    }
  });
};

// Inicializa scroll suave al formulario
const initScrollToForm = () => {
  const btn = safeGetElement('btnNewEntry');
  const card = safeGetElement('cardForm');
  
  if (btn && card) {
    btn.addEventListener('click', () => {
      card.scrollIntoView({ behavior:'smooth', block:'start' });
      card.style.outline = '2px solid var(--primary)';
      setTimeout(() => { card.style.outline = ''; }, 1600);
      
      // Enfocar primer campo del formulario
      const firstInput = card.querySelector('input, textarea');
      if (firstInput) setTimeout(() => firstInput.focus(), 500);
    });
  }
};

/*
const initForm = () => {
  const form = safeGetElement('historialForm');
  if (!form) return;
  
  // Validación en tiempo real
  form.querySelectorAll('input[required], textarea[required]').forEach(input => {
    input.addEventListener('blur', () => validateField(input));
    input.addEventListener('input', () => {
      const initForm = () => {
        const button = safeGetElement('btnGuardarNota');
        if (!button) return;

        button.addEventListener('click', async () => {
          const data = window.smiletrackHistoriaData || {};
          const pacienteId = data.pacienteId;
          if (!pacienteId) {
            showToast('No hay un paciente seleccionado para guardar la nota.', 'error');
            return;
          }

          const diagnosticoElement = safeGetElement('diagnostico_principal');
          const diagnostico = diagnosticoElement?.value === '__otro__'
            ? safeGetElement('diagnostico_principal_otro')?.value.trim()
            : diagnosticoElement?.value.trim();
          const procedimiento = safeGetElement('evolucion_clinica')?.value.trim()
            || safeGetElement('odontograma_observaciones')?.value.trim()
            || '';
          const citaId = data.citaId || Number(new URLSearchParams(window.location.search).get('citaId')) || null;

          button.disabled = true;
          const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
          try {
            const response = await fetch('/historia-clinica/st-odo-03-historial/guardar-nota', {
              method: 'POST',
            const initForm = () => {
              const button = safeGetElement('btnGuardarNota');
              if (!button) return;
              button.addEventListener('click', async () => {
                const data = window.smiletrackHistoriaData || {};
                const pacienteId = data.pacienteId;
                if (!pacienteId) {
                  showToast('No hay un paciente seleccionado para guardar la nota.', 'error');
                  return;
                }
                const diagnosticoElement = safeGetElement('diagnostico_principal');
                const diagnostico = diagnosticoElement?.value === '__otro__'
                  ? safeGetElement('diagnostico_principal_otro')?.value.trim()
                  : diagnosticoElement?.value.trim();
                const procedimiento = safeGetElement('evolucion_clinica')?.value.trim()
                  || safeGetElement('odontograma_observaciones')?.value.trim()
                  || '';
                const citaId = data.citaId || Number(new URLSearchParams(window.location.search).get('citaId')) || null;
                button.disabled = true;
                const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
                try {
                  const response = await fetch('/historia-clinica/st-odo-03-historial/guardar-nota', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json', ...(token ? { 'X-CSRF-TOKEN': token } : {}) },
                    body: JSON.stringify({ pacienteId, citaId, diagnostico, procedimiento })
                  });
                  const result = await response.json();
                  if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo guardar la nota.');
                  const nuevaNota = {
                    ...result.nota,
                    categoria: 'nota',
                    fecha: `${result.nota.fecha}T12:00:00`,
                    profesional: result.nota.doctor,
                    citaId
                  };
                  data.lineaDeTiempo = [nuevaNota, ...(data.lineaDeTiempo || [])];
                  data.notasClinicas = [nuevaNota, ...(data.notasClinicas || [])];
                  renderHistorial(data.lineaDeTiempo);
                  showToast('Nota clínica registrada.', 'success');
                  if (diagnosticoElement) diagnosticoElement.value = '';
                  if (safeGetElement('evolucion_clinica')) safeGetElement('evolucion_clinica').value = '';
                } catch (error) {
                  showToast(error.message || 'No se pudo guardar la nota.', 'error');
                } finally {
                  button.disabled = false;
                }
              });
            };

      */

const initFormularioClinico = () => {
  const form = safeGetElement('historia-clinica-form');
  if (!form) return;

  document.getElementById('btnRestablecerValores')?.addEventListener('click', () => {
    if (!window.confirm('¿Restablecer los valores guardados? Se perderán los cambios no guardados.')) return;
    window.location.reload();
  });

  const iniciarNuevaConsulta = (confirmar = true) => {
    if (confirmar && !window.confirm('¿Iniciar una nueva consulta clínica? Los cambios no guardados se perderán.')) return;
    form.reset();
    window.smiletrackHistoriaData.consultaClinicaId = null;
    diagnosticosSecundarios.clear();
    renderDiagnosticosSecundarios();
    document.querySelectorAll('#sintomasSignosGrid input[type="checkbox"]').forEach(input => {
      input.checked = false;
    });
    const data = window.smiletrackHistoriaData;
    const alergias = Array.isArray(data.alergias) ? data.alergias.join(', ') : '';
    const alergiasField = document.getElementById('alergias_form');
    if (alergiasField) alergiasField.value = alergias;
    const antecedentes = document.getElementById('antecedentes_medicos');
    if (antecedentes) antecedentes.value = data.antecedentesMedicos || '';
    const diagnosticoHistorico = document.getElementById('diagnosticoPrincipalHistorico');
    if (diagnosticoHistorico) diagnosticoHistorico.hidden = true;
    const secundariosHistoricos = document.getElementById('diagnosticosSecundariosHistoricos');
    if (secundariosHistoricos) secundariosHistoricos.hidden = true;
    showToast('Nueva consulta iniciada. Guarda para crear su registro.', 'success');
    safeGetElement('motivo_consulta')?.focus();
  };

  document.getElementById('btnNuevaConsultaClinica')?.addEventListener('click', () => iniciarNuevaConsulta());

  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    const pacienteId = window.smiletrackHistoriaData?.pacienteId;
    if (!pacienteId) {
      showToast('Selecciona un paciente antes de guardar la historia', 'warning');
      return;
    }

    const value = id => safeGetElement(id)?.value?.trim() || '';
    const codigoPrincipal = value('diagnostico_principal');
    if (!codigoPrincipal) {
      showToast('Selecciona el diagnóstico principal del catálogo CIE-10', 'warning');
      safeGetElement('diagnostico_principal')?.focus();
      return;
    }
    const button = form.querySelector('button[type="submit"]');
    if (button) button.disabled = true;

    try {
      const diagnosticoPrincipal = await cargarDescripcionCie10(codigoPrincipal);
      if (!diagnosticoPrincipal) {
        throw new Error('Selecciona un código válido del catálogo oficial CIE-10.');
      }
      const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value;
      const response = await fetch('/historia-clinica/st-odo-03-historial/guardar-formulario', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', ...(token ? { 'RequestVerificationToken': token } : {}) },
        body: JSON.stringify({
          pacienteId,
          consultaClinicaId: window.smiletrackHistoriaData?.consultaClinicaId,
          citaId: window.smiletrackHistoriaData?.citaId || Number(new URLSearchParams(window.location.search).get('citaId')) || null,
          proximaCitaId: Number(value('proximaCitaEstructurada')) || null,
          motivoConsulta: value('motivo_consulta'),
          enfermedadActual: value('enfermedad_actual'),
          antecedentesMedicos: value('antecedentes_medicos'),
          sintomasSignos: Array.from(document.querySelectorAll('#sintomasSignosGrid input[type="checkbox"]:checked')).map(input => input.value),
          habitos: value('habitos'),
          alergias: value('alergias_form'),
          hallazgos: value('hallazgos'),
          odontogramaObservaciones: value('odontograma_observaciones'),
          examenesComplementarios: value('examenes_complementarios'),
          diagnosticoPrincipalCodigo: diagnosticoPrincipal.codigo,
          diagnosticosSecundariosCodigos: Array.from(diagnosticosSecundarios.keys()),
          evolucionClinica: value('evolucion_clinica'),
          prescripcion: value('prescripcion')
        })
      });
      const result = await response.json();
      if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo guardar la historia');
      window.smiletrackHistoriaData.consultaClinicaId = result.consultaClinicaId;
      showToast('Historia clínica guardada correctamente', 'success');
    } catch (error) {
      console.error('Error al guardar la historia clínica:', error);
      showToast(error.message || 'No se pudo guardar la historia clínica', 'error');
    } finally {
      if (button) button.disabled = false;
    }
  });
};

const initAccionesPaciente = () => {
  const dialog = document.getElementById('patientSearchDialog');
  const input = document.getElementById('patientSearchInput');
  const status = document.getElementById('patientSearchStatus');
  const results = document.getElementById('patientSearchResults');
  const buscar = document.getElementById('runPatientSearch');
  if (!dialog || !input || !status || !results || !buscar) return;

  let mode = 'search';
  let requestSequence = 0;

  const buscarPacientes = async () => {
    const busqueda = input.value.trim();
    const sequence = ++requestSequence;
    results.replaceChildren();
    if (busqueda.length === 1) {
      status.textContent = 'Escribe al menos dos caracteres para buscar.';
      return;
    }

    status.textContent = busqueda
      ? 'Buscando pacientes…'
      : 'Cargando pacientes vinculados a este profesional…';
    buscar.disabled = true;
    try {
      const query = new URLSearchParams({ busqueda });
      const response = await fetch(`/historia-clinica/st-odo-03-historial/buscar-pacientes?${query}`, {
        headers: { Accept: 'application/json' },
        credentials: 'same-origin'
      });
      const contentType = response.headers.get('content-type') || '';
      if (!contentType.includes('application/json')) {
        throw new Error('No se recibió una respuesta de búsqueda válida. Recarga la página e inicia sesión de nuevo.');
      }
      const data = await response.json();
      if (!response.ok || !data.success) {
        if (response.status === 401 || response.status === 403) {
          throw new Error('Tu sesión no tiene permiso para buscar pacientes. Inicia sesión de nuevo.');
        }
        throw new Error(data.message || 'No se pudieron buscar pacientes.');
      }
      if (sequence !== requestSequence) return;

      if (!data.pacientes.length) {
        status.textContent = 'No se encontraron pacientes a los que tengas acceso.';
        return;
      }

      status.textContent = data.hayMasPacientes
        ? `Mostrando los primeros ${data.pacientes.length} pacientes vinculados. Escribe para filtrar la lista.`
        : busqueda
          ? `${data.pacientes.length} paciente(s) encontrado(s).`
          : `${data.pacientes.length} paciente(s) vinculado(s) a este profesional.`;
      data.pacientes.forEach(paciente => {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'patient-search-result';
        const nombre = document.createElement('strong');
        nombre.textContent = paciente.nombre;
        const documento = document.createElement('small');
        documento.textContent = paciente.documento;
        button.append(nombre, documento);
        button.addEventListener('click', () => {
          const url = new URL('/historia-clinica/st-odo-03-historial', window.location.origin);
          url.searchParams.set('pacienteId', paciente.id);
          if (mode === 'new') url.searchParams.set('nuevaConsulta', '1');
          window.location.assign(url);
        });
        results.appendChild(button);
      });
    } catch (error) {
      if (sequence === requestSequence) {
        status.textContent = error.message || 'No se pudieron buscar pacientes.';
      }
    } finally {
      if (sequence === requestSequence) buscar.disabled = false;
    }
  };

  const abrirBusqueda = nextMode => {
    mode = nextMode;
    document.getElementById('patientSearchTitle').textContent =
      nextMode === 'new' ? 'Seleccionar paciente para nueva historia' : 'Buscar paciente';
    input.value = '';
    results.replaceChildren();
    status.textContent = 'Cargando pacientes vinculados a este profesional…';
    if (!dialog.open) {
      if (typeof dialog.showModal === 'function') dialog.showModal();
      else dialog.setAttribute('open', '');
    }
    input.focus();
    void buscarPacientes();
  };

  document.getElementById('btnBuscarPaciente')?.addEventListener('click', () => abrirBusqueda('search'));
  document.getElementById('btnNuevaHistoria')?.addEventListener('click', () => {
    if (!window.smiletrackHistoriaData?.pacienteId) {
      abrirBusqueda('new');
      return;
    }
    if (window.smiletrackHistoriaData.citaId) {
      showToast('Esta historia está vinculada a una cita; usa “Finalizar consulta” para guardar su evolución.', 'warning');
      return;
    }
    document.getElementById('btnNuevaConsultaClinica')?.click();
  });
  document.getElementById('closePatientSearch')?.addEventListener('click', () => {
    if (typeof dialog.close === 'function') dialog.close();
    else dialog.removeAttribute('open');
  });
  buscar.addEventListener('click', buscarPacientes);
  input.addEventListener('keydown', event => {
    if (event.key === 'Enter') {
      event.preventDefault();
      buscarPacientes();
    }
  });
  input.addEventListener('input', debounce(buscarPacientes, 250));
};

const initCamposDinamicosHistoria = () => {
  const symptomInput = document.getElementById('nuevoSintomaSigno');
  const addSymptomButton = document.getElementById('btnAgregarSintomaSigno');
  const addSymptom = () => {
    if (!symptomInput) return;
    if (!agregarSintomaSigno(symptomInput.value)) {
      showToast('Escribe un síntoma o signo antes de agregarlo', 'warning');
      symptomInput.focus();
      return;
    }
    symptomInput.value = '';
    symptomInput.focus();
  };
  addSymptomButton?.addEventListener('click', addSymptom);
  symptomInput?.addEventListener('keydown', event => {
    if (event.key === 'Enter') {
      event.preventDefault();
      addSymptom();
    }
  });
  initBusquedaCie10();
};

const initAdjuntosClinicos = () => {
      const button = document.getElementById('btnAdjuntarEstudio');
      const input = document.getElementById('inputArchivosEstudio');
      const grid = document.getElementById('fileGrid');
      const dropZone = document.getElementById('uploadBox');
      const uploadButton = document.getElementById('btnSubirEstudios');
      const form = document.getElementById('historia-clinica-form');
      if (!button || !input || !grid || !dropZone || !uploadButton || !form) return;

      const pendingFiles = [];
      let uploading = false;
      const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
      const formatBytes = bytes => bytes < 1024 * 1024
        ? `${(bytes / 1024).toFixed(1)} KB`
        : `${(bytes / (1024 * 1024)).toFixed(1)} MB`;

      const renderPendingFiles = () => {
        grid.querySelectorAll('.pending-file').forEach(item => item.remove());
        pendingFiles.forEach((file, index) => {
          const item = document.createElement('article');
          item.className = 'file-item pending-file';
          const name = document.createElement('strong');
          name.textContent = file.name;
          const details = document.createElement('span');
          details.textContent = `${formatBytes(file.size)} · Pendiente por subir`;
          const remove = document.createElement('button');
          remove.type = 'button';
          remove.className = 'file-remove-btn';
          remove.textContent = '×';
          remove.disabled = uploading;
          remove.setAttribute('aria-label', `Quitar ${file.name}`);
          remove.addEventListener('click', () => {
            pendingFiles.splice(index, 1);
            renderPendingFiles();
          });
          item.append(name, details, remove);
          grid.insertBefore(item, dropZone);
        });
        uploadButton.textContent = `Subir seleccionados (${pendingFiles.length})`;
        uploadButton.disabled = pendingFiles.length === 0 || uploading;
        button.disabled = uploading;
        dropZone.setAttribute('aria-disabled', String(uploading));
      };

      const renderAttachedFile = documentInfo => {
        const item = document.createElement('article');
        item.className = 'file-item';
        const meta = document.createElement('div');
        meta.className = 'file-meta';
        const link = document.createElement('a');
        link.href = `/historia-clinica/documentos-clinicos/descargar/${encodeURIComponent(documentInfo.id)}`;
        link.textContent = documentInfo.nombreArchivo || 'Estudio clínico';
        link.target = '_blank';
        link.rel = 'noopener';
        const size = document.createElement('span');
        size.textContent = formatBytes(documentInfo.tamanoBytes || 0);
        const remove = document.createElement('button');
        remove.type = 'button';
        remove.className = 'file-remove-btn';
        remove.textContent = '×';
        remove.setAttribute('aria-label', `Quitar ${link.textContent}`);
        remove.addEventListener('click', async () => {
          if (!window.confirm(`¿Quieres quitar el estudio "${link.textContent}"?`)) return;
          remove.disabled = true;
          try {
            const response = await fetch(`/historia-clinica/st-aux-08-documentos-clinicos/eliminar/${encodeURIComponent(documentInfo.id)}`, {
              method: 'DELETE',
              headers: { 'X-CSRF-TOKEN': token, 'RequestVerificationToken': token }
            });
            const result = await response.json().catch(() => ({}));
            if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo quitar el estudio');
            item.remove();
            showToast('Estudio quitado correctamente', 'success');
          } catch (error) {
            showToast(error.message || 'No se pudo quitar el estudio', 'error');
            remove.disabled = false;
          }
        });
        meta.append(link, size);
        item.append(meta, remove);
        grid.insertBefore(item, dropZone);
      };

      const loadAttachedFiles = async () => {
        const pacienteId = window.smiletrackHistoriaData?.pacienteId;
        if (!pacienteId) return;
        try {
          const response = await fetch(`/historia-clinica/st-aux-08-documentos-clinicos/data?pacienteId=${encodeURIComponent(pacienteId)}`);
          if (!response.ok) throw new Error(`HTTP ${response.status}`);
          (await response.json()).forEach(renderAttachedFile);
        } catch (error) {
          showToast(error.message || 'No se pudieron cargar los estudios adjuntos', 'error');
        }
      };

      const stageFiles = files => {
        const allowed = ['image/jpeg', 'image/png', 'application/pdf'];
        files.forEach(file => {
          if (file.size > 10 * 1024 * 1024 || !allowed.includes(file.type)) {
            showToast(`${file.name}: usa JPG, PNG o PDF de máximo 10 MB`, 'error');
            return;
          }
          pendingFiles.push(file);
        });
        renderPendingFiles();
      };

      const uploadSelectedFiles = async () => {
        const pacienteId = window.smiletrackHistoriaData?.pacienteId;
        if (!pacienteId || !pendingFiles.length) return;
        uploading = true;
        renderPendingFiles();
        for (const file of [...pendingFiles]) {
          const payload = new FormData();
          payload.append('pacienteId', pacienteId);
          payload.append('tipo', 'Estudio clínico');
          payload.append('observacion', 'Adjunto desde el formulario de historia clínica');
          payload.append('archivo', file, file.name);
          try {
            const response = await fetch('/historia-clinica/st-aux-08-documentos-clinicos/subir', {
              method: 'POST',
              headers: { 'X-CSRF-TOKEN': token, 'RequestVerificationToken': token },
              body: payload
            });
            const result = await response.json().catch(() => ({}));
            if (!response.ok || !result.success) throw new Error(result.message || 'No se pudo adjuntar el estudio');
            renderAttachedFile({ id: result.id, nombreArchivo: result.nombreArchivo || file.name, tamanoBytes: file.size });
            pendingFiles.splice(pendingFiles.indexOf(file), 1);
            showToast(`${file.name} se adjuntó correctamente`, 'success');
          } catch (error) {
            showToast(error.message || 'No se pudo adjuntar el estudio', 'error');
          }
          renderPendingFiles();
        }
        uploading = false;
        renderPendingFiles();
      };

      button.addEventListener('click', () => input.click());
      uploadButton.addEventListener('click', uploadSelectedFiles);
      dropZone.addEventListener('click', () => input.click());
      input.addEventListener('change', () => {
        stageFiles(Array.from(input.files || []));
        input.value = '';
      });
      dropZone.addEventListener('drop', event => {
        event.preventDefault();
        stageFiles(Array.from(event.dataTransfer?.files || []));
      });
      dropZone.addEventListener('dragover', event => event.preventDefault());
      renderPendingFiles();
      loadAttachedFiles();
    };
const init = async () => {
  initAccionesPaciente();
  initSidebar();
  initScrollToForm();
  initCamposDinamicosHistoria();
  initFormularioClinico();
  initAdjuntosClinicos();
  //  — Registrar los filtros antes de renderizar los datos clínicos.
  initFiltrosLineaDeTiempo();
  initAccionesOdontogramaHistorial();
  initAccionesNotas();
  initFinalizarConsulta();
  
  // Cargar datos desde localStorage
  const data = historiaStorage.load();
  const p = data.paciente;
  
  // Actualizar metadatos del header
  const metaEl = safeGetElement('patientMeta');
  if (metaEl) {
    const edad = calcEdad(p.fechaNacimiento);
    const edadTexto = edad !== null ? `${edad} años` : 'edad no registrada';
    metaEl.textContent = `${p.nombre} · ${edadTexto} · ${p.grupoSanguineo}`;
    metaEl.setAttribute('aria-label', `Paciente: ${p.nombre}, ${edadTexto}, grupo sanguíneo ${p.grupoSanguineo}`);
  }
  
  // Actualizar botón de código HC
  const hcBtn = safeGetElement('hcBtn');
  if (hcBtn) hcBtn.textContent = `🗂 ${p.codigoHC}`;

  //  — Si existe paciente activo, se rellena la plantilla editable con la última
  // información clínica real disponible; si no hay paciente, se deja en blanco.
  renderPacienteInfoShell(p);
  poblarFormularioHistoria(window.smiletrackHistoriaData || {});
  
  // Renderizar componentes con datos cargados
  renderAlertas({
    alergias: [...p.alergias],
    medicamentos: [...p.medicamentos],
    grupoSanguineo: p.grupoSanguineo
  });
  // Mostrar ficha completa antes del odontograma y la línea de tiempo.
  renderResumenPaciente(p);
  renderOdontogramaActual();
  renderHistorial([...p.historial].sort((a,b) => new Date(b.fecha) - new Date(a.fecha)));
  const profesionales = [...new Set(lineaDeTiempoActual
    .map(evento => evento.profesional || evento.doctor)
    .filter(Boolean))].sort((a, b) => a.localeCompare(b, 'es'));
  const filtroProfesional = safeGetElement('timelineProfessional');
  profesionales.forEach(nombre => {
    const option = document.createElement('option');
    option.value = nombre;
    option.textContent = nombre;
    filtroProfesional?.appendChild(option);
  });
  await initObservacionesCita();

  if (new URLSearchParams(window.location.search).get('nuevaConsulta') === '1') {
    const nuevaConsulta = safeGetElement('btnNuevaConsultaClinica');
    if (nuevaConsulta && !window.smiletrackHistoriaData?.citaId) nuevaConsulta.click();
    const url = new URL(window.location.href);
    url.searchParams.delete('nuevaConsulta');
    window.history.replaceState({}, '', url);
  }
  
  // Limpieza al unload
  window.addEventListener('beforeunload', () => {
    // Remover listeners en implementación SPA real
  });
};

// Ejecutar al cargar DOM
document.addEventListener('DOMContentLoaded', init);
