 /**
 * SMILETRACK — ODONTOGRAMA DIGITAL 3D
 */

// ═══════════════════════════════════════════════════════════════════
//  UTILIDADES
// ═══════════════════════════════════════════════════════════════════

const safeGetElement = (id) => {
    const el = document.getElementById(id);
    if (!el) console.warn(`[SmileTrack] Elemento no encontrado: #${id}`);
    return el;
};

const getAntiForgeryToken = () =>
    document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';

const showToast = (message, type = 'success') => {
    const toast = safeGetElement('toast');
    if (!toast) return;
    toast.textContent = message;
    toast.className = `toast ${type === 'error' ? 'error' : type === 'warning' ? 'warning' : ''} show`;
    if (toast._timeoutId) clearTimeout(toast._timeoutId);
    toast._timeoutId = setTimeout(() => toast.classList.remove('show'), 3000);
};

const escapeHtml = (value) => String(value ?? '').replace(/[&<>'"]/g, (character) => ({
    '&': '&amp;',
    '<': '&lt;',
    '>': '&gt;',
    "'": '&#39;',
    '"': '&quot;'
})[character]);

// ═══════════════════════════════════════════════════════════════════
//  CONFIGURACIÓN
// ═══════════════════════════════════════════════════════════════════

const ESTADOS = [
    { key: 'caries',     label: 'Caries',     color: '#ff4d6d', ico: '⚠️' },
    { key: 'endodoncia', label: 'Endodoncia', color: '#378ADD', ico: '🔬' },
    { key: 'sellante',   label: 'Sellante',   color: '#f4a62a', ico: '🛡️' },
    { key: 'placa',      label: 'Placa',      color: '#1D9E75', ico: '🦠' },
    { key: 'sano',       label: 'Sano',       color: '#00d4ff', ico: '✅' },
    { key: 'obturacion', label: 'Obturación', color: '#0f766e', ico: '◉' },
    { key: 'restauracion', label: 'Restauración', color: '#10b981', ico: '◈' },
    { key: 'corona',     label: 'Corona',     color: '#a855f7', ico: '⬡' },
    { key: 'extraccion', label: 'Extracción', color: '#64748b', ico: '×' },
    { key: 'ausente',    label: 'Ausente',    color: '#94a3b8', ico: '—' },
    { key: 'implante',   label: 'Implante',   color: '#0369a1', ico: '▣' },
    { key: 'fractura',   label: 'Fractura',   color: '#dc2626', ico: '⌁' },
    { key: 'protesis',   label: 'Prótesis',   color: '#c2410c', ico: '◇' },
];

const MODELO_ADULTO = window.SmileTrackOdontograma3DConfig.modelId;
const SKETCHFAB_API_VERSION = window.SmileTrackOdontograma3DConfig.apiVersion;

const MAPEO_FDI = {
    '11': 'Incisivo Central Superior Derecho',   '12': 'Incisivo Lateral Superior Derecho',
    '13': 'Canino Superior Derecho',             '14': 'Primer Premolar Superior Derecho',
    '15': 'Segundo Premolar Superior Derecho',   '16': 'Primer Molar Superior Derecho',
    '17': 'Segundo Molar Superior Derecho',      '18': 'Tercer Molar Superior Derecho',
    '21': 'Incisivo Central Superior Izquierdo', '22': 'Incisivo Lateral Superior Izquierdo',
    '23': 'Canino Superior Izquierdo',           '24': 'Primer Premolar Superior Izquierdo',
    '25': 'Segundo Premolar Superior Izquierdo', '26': 'Primer Molar Superior Izquierdo',
    '27': 'Segundo Molar Superior Izquierdo',    '28': 'Tercer Molar Superior Izquierdo',
    '31': 'Incisivo Central Inferior Izquierdo', '32': 'Incisivo Lateral Inferior Izquierdo',
    '33': 'Canino Inferior Izquierdo',           '34': 'Primer Premolar Inferior Izquierdo',
    '35': 'Segundo Premolar Inferior Izquierdo', '36': 'Primer Molar Inferior Izquierdo',
    '37': 'Segundo Molar Inferior Izquierdo',    '38': 'Tercer Molar Inferior Izquierdo',
    '41': 'Incisivo Central Inferior Derecho',   '42': 'Incisivo Lateral Inferior Derecho',
    '43': 'Canino Inferior Derecho',             '44': 'Primer Premolar Inferior Derecho',
    '45': 'Segundo Premolar Inferior Derecho',   '46': 'Primer Molar Inferior Derecho',
    '47': 'Segundo Molar Inferior Derecho',   '48': 'Tercer Molar Inferior Derecho',
    '51': 'Incisivo Central Superior Temporal Derecho', '52': 'Incisivo Lateral Superior Temporal Derecho',
    '53': 'Canino Superior Temporal Derecho', '54': 'Primer Molar Superior Temporal Derecho',
    '55': 'Segundo Molar Superior Temporal Derecho',
    '61': 'Incisivo Central Superior Temporal Izquierdo', '62': 'Incisivo Lateral Superior Temporal Izquierdo',
    '63': 'Canino Superior Temporal Izquierdo', '64': 'Primer Molar Superior Temporal Izquierdo',
    '65': 'Segundo Molar Superior Temporal Izquierdo',
    '71': 'Incisivo Central Inferior Temporal Izquierdo', '72': 'Incisivo Lateral Inferior Temporal Izquierdo',
    '73': 'Canino Inferior Temporal Izquierdo', '74': 'Primer Molar Inferior Temporal Izquierdo',
    '75': 'Segundo Molar Inferior Temporal Izquierdo',
    '81': 'Incisivo Central Inferior Temporal Derecho', '82': 'Incisivo Lateral Inferior Temporal Derecho',
    '83': 'Canino Inferior Temporal Derecho', '84': 'Primer Molar Inferior Temporal Derecho',
    '85': 'Segundo Molar Inferior Temporal Derecho'
};
const MAPEO_FDI_PERMANENTE = Object.fromEntries(
    Object.entries(MAPEO_FDI).filter(([numero]) => Number(numero[0]) >= 1 && Number(numero[0]) <= 4)
);

// ═══════════════════════════════════════════════════════════════════
//  ESTADO GLOBAL
// ═══════════════════════════════════════════════════════════════════

let apiActual = null;
let apiListo = false;
let seleccionadoNodeId = null;
let seleccionadoNombre = "";
let seleccionadoNumeroFDI = null;
let baseDatosTratamientos = {};
let mapeoFDI = {};
let mapaNodos = {};
let mapeoActivo = false;
let dienteActualMapeo = null;
let tooltipVisible = false;
let ultimoInstanceId = null;

const config = window.smiletrackOdontogramaConfig || {};
const paciente = {
    id: config.pacienteId || null,
    historiaId: config.historiaId || null,
    nombre: config.pacienteNombre || 'Paciente',
    codigoHC: config.codigoHC || '',
    fechaNacimiento: config.fechaNacimiento || '',
    // Yeray (2025): citaId activa inyectada por la vista si el profesional
    // llegó desde la agenda. Se usa en persistirEstado() para registrar
    // la trazabilidad diente↔cita en Registro_Odontograma.
    citaId: config.citaId || null,
};

// ═══════════════════════════════════════════════════════════════════
//  PERSISTENCIA
// ═══════════════════════════════════════════════════════════════════

function cargarDatos() {
    baseDatosTratamientos = {};
    mapeoFDI = {};

    try {
        if (config.estadoPersistido) {
            const persistido = typeof config.estadoPersistido === 'string' ? JSON.parse(config.estadoPersistido) : config.estadoPersistido;
            if (persistido?.registros) baseDatosTratamientos = persistido.registros;
            if (persistido?.mapeoFDI) mapeoFDI = persistido.mapeoFDI;
        }

        baseDatosTratamientos = normalizarRegistros(baseDatosTratamientos);
        if (!mapeoFDI || typeof mapeoFDI !== 'object' || Array.isArray(mapeoFDI)) {
            mapeoFDI = {};
        }
    } catch (e) {
        console.error('No se pudieron cargar los datos persistidos del odontograma.', e);
        baseDatosTratamientos = {};
        mapeoFDI = {};
    }

    try {
        localStorage.removeItem('odontograma_historial');
        localStorage.removeItem('odontograma_mapeo_fdi');
    } catch (e) {
        console.warn('No se pudo borrar el estado local heredado del odontograma.', e);
    }
}

function normalizarRegistros(registros) {
    if (!registros || typeof registros !== 'object' || Array.isArray(registros)) {
        return {};
    }

    return Object.fromEntries(Object.entries(registros).map(([instanceID, datos]) => {
        const pieza = datos && typeof datos === 'object' && !Array.isArray(datos) ? datos : {};
        const tratamientos = pieza.tratamientos ?? pieza.Tratamientos;
        return [instanceID, {
            nombrePieza: pieza.nombrePieza ?? pieza.NombrePieza ?? '',
            tratamientos: Array.isArray(tratamientos)
                ? tratamientos.map(tratamiento => ({
                    key: tratamiento.key ?? tratamiento.Key ?? '',
                    obs: tratamiento.obs ?? tratamiento.Obs ?? '',
                    fecha: tratamiento.fecha ?? tratamiento.Fecha ?? '',
                    profesional: tratamiento.profesional ?? tratamiento.Profesional ?? ''
                }))
                : []
        }];
    }));
}

async function persistirEstado({ mostrarToast: shouldShowToast = true } = {}) {
    if (!Number.isInteger(Number(paciente.id)) || Number(paciente.id) <= 0) {
        if (shouldShowToast) showToast('No hay un paciente válido seleccionado.', 'error');
        return false;
    }

    try {
        const response = await fetch('/historia-clinica/st-odo-04-odontograma/guardar', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'X-CSRF-TOKEN': getAntiForgeryToken()
            },
            credentials: 'same-origin',
            body: JSON.stringify({
                pacienteId: paciente.id,
                // Yeray (2025): se incluye citaId para trazabilidad diente↔cita.
                // Si no hay cita activa (config.citaId es null/undefined) se omite,
                // lo que equivale al comportamiento anterior (IdCita = null en BD).
                citaId: config.citaId || null,
                registros: baseDatosTratamientos,
                mapeoFDI: mapeoFDI
            })
        });

        const data = await response.json().catch(() => ({}));
        if (!response.ok || data.success === false) {
            throw new Error(data.message || 'No se pudo guardar en el servidor');
        }

        if (shouldShowToast) showToast('✅ Cambios guardados correctamente', 'success');
        return true;
    } catch (e) {
        console.error('No se pudo guardar el odontograma en el servidor.', e);
        if (shouldShowToast) showToast('No se pudieron guardar los cambios en el servidor.', 'error');
        return false;
    }
}

// ═══════════════════════════════════════════════════════════════════
//  NOMENCLATURA
// ═══════════════════════════════════════════════════════════════════

function obtenerNombreNodo(instanceID) {
    return mapaNodos[instanceID] || `PIEZA ${instanceID}`;
}

function obtenerNombrePieza(nodeName, instanceID) {
    if (mapeoFDI[instanceID]) {
        const num = mapeoFDI[instanceID];
        return `${num} - ${MAPEO_FDI[num] || 'Pieza Dental'}`;
    }
    return nodeName ? nodeName.toUpperCase() : `PIEZA ${instanceID}`;
}

function obtenerEstadosActualesPorFDI() {
    const estados = {};
    Object.entries(baseDatosTratamientos || {}).forEach(([instanceID, pieza]) => {
        const numeroFDI = mapeoFDI[instanceID] || String(instanceID).match(/^fdi-(\d{2})$/)?.[1];
        if (!Object.prototype.hasOwnProperty.call(MAPEO_FDI, numeroFDI)) return;

        const tratamientos = Array.isArray(pieza?.tratamientos) ? pieza.tratamientos : [];
        const actual = tratamientos[tratamientos.length - 1];
        if (actual?.key) estados[numeroFDI] = actual.key;
    });
    return estados;
}

function renderOdontogramaFDI() {
    const container = safeGetElement('odontogramaFdiChart');
    const odontograma = window.SmileTrackOdontogramaFDI;
    if (!container || typeof odontograma?.render !== 'function') return;

    ocultarTooltipFDI();
    odontograma.render(container, obtenerEstadosActualesPorFDI(), seleccionarPiezaFDI, mostrarTooltipFDI, seleccionadoNumeroFDI);
}

function resolverInstanceIdFDI(numeroFDI) {
    const instanciaFallback = `fdi-${numeroFDI}`;
    const instanciasMapeadas = Object.keys(mapeoFDI)
        .filter(id => String(mapeoFDI[id]) === String(numeroFDI));
    const candidatos = [
        ...instanciasMapeadas.filter(id => id !== instanciaFallback),
        instanciaFallback,
        ...instanciasMapeadas
    ];

    return candidatos.find(id =>
        Array.isArray(baseDatosTratamientos[id]?.tratamientos)
        && baseDatosTratamientos[id].tratamientos.length > 0
    ) || candidatos[0];
}

function seleccionarPiezaFDI(numeroFDI) {
    if (!Object.prototype.hasOwnProperty.call(MAPEO_FDI, numeroFDI)) return;

    ocultarTooltipFDI();
    seleccionadoNodeId = resolverInstanceIdFDI(numeroFDI);
    seleccionadoNumeroFDI = numeroFDI;
    seleccionadoNombre = `${numeroFDI} - ${MAPEO_FDI[numeroFDI]}`;
    abrirPanelDiagnostico();
}

// ═══════════════════════════════════════════════════════════════════
//  TOOLTIP HOVER
// ═══════════════════════════════════════════════════════════════════

function generarTooltipContent(hoverName, instanceID) {
    const historialPieza = baseDatosTratamientos[instanceID];
    let content = `<div class="tooltip-header">${escapeHtml(hoverName)}</div>`;

    if (historialPieza && historialPieza.tratamientos && historialPieza.tratamientos.length > 0) {
        const tratamientos = historialPieza.tratamientos;
        const actual = tratamientos[tratamientos.length - 1];
        const est = ESTADOS.find(x => x.key === actual.key) || { label: 'Estado no reconocido', color: '#64748b' };

                content += `
            <div class="tooltip-section">
                <div class="tooltip-label">Estado Actual</div>
                <div class="tooltip-current">
                    <div class="tooltip-current-status" style="color:${est.color};">● ${escapeHtml(est.label.toUpperCase())}</div>
                    ${actual.obs ? `<div class="tooltip-current-obs">"${escapeHtml(actual.obs)}"</div>` : ''}
                    ${actual.profesional ? `<div class="tooltip-current-doctor">👨‍⚕️ ${escapeHtml(actual.profesional)}</div>` : ''}
                </div>
            </div>
        `;

        if (tratamientos.length > 1) {
            content += `<div class="tooltip-section"><div class="tooltip-history-title">📊 Historial (${tratamientos.length})</div>`;
            for (let i = tratamientos.length - 1; i >= 0; i--) {
                const t = tratamientos[i];
                const e = ESTADOS.find(x => x.key === t.key) || { label: 'Estado no reconocido', color: '#64748b' };
                const f = new Date(t.fecha).toLocaleString('es-ES', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
             content += `
                    <div class="tooltip-history-item">
                        <div class="tooltip-history-status" style="color:${e.color};">● ${escapeHtml(e.label)}</div>
                        ${t.obs ? `<div class="tooltip-history-obs">"${escapeHtml(t.obs)}"</div>` : ''}
                        ${t.profesional ? `<div class="tooltip-history-doctor">👨‍⚕️ ${escapeHtml(t.profesional)}</div>` : ''}
                        <div class="tooltip-history-date">${escapeHtml(f)}</div>
                    </div>
                `;
            }
            content += '</div>';
        }
    } else {
        content += `<div class="tooltip-empty">Sin registros de tratamiento</div>`;
    }
    return content;
}

function mostrarTooltipFDI(numeroFDI, toothElement) {
    const tooltip = safeGetElement('holo-tooltip');
    if (numeroFDI == null || !toothElement || !tooltip) {
        ocultarTooltipFDI();
        return;
    }

    const instanceID = resolverInstanceIdFDI(numeroFDI);
    tooltip.innerHTML = generarTooltipContent(
        `${numeroFDI} - ${MAPEO_FDI[numeroFDI]}`,
        instanceID
    );
    tooltip.style.display = 'block';
    tooltipVisible = false;

    const bounds = toothElement.getBoundingClientRect();
    actualizarPosicionTooltip({
        clientX: bounds.left + bounds.width / 2,
        clientY: bounds.top + bounds.height / 2
    });
}

function ocultarTooltipFDI() {
    const tooltip = safeGetElement('holo-tooltip');
    if (tooltip) tooltip.style.display = 'none';
    tooltipVisible = false;
    ultimoInstanceId = null;
    ocultarFlechaTooltip();
}

function actualizarPosicionTooltip(e) {
    const tooltip = safeGetElement('holo-tooltip');
    if (!tooltip) return;
    let x = e.clientX + 20, y = e.clientY + 20;
    const rect = tooltip.getBoundingClientRect();
    if (x + 320 > window.innerWidth) x = e.clientX - 340;
    if (y + rect.height > window.innerHeight) y = e.clientY - rect.height - 20;
    tooltip.style.left = x + 'px';
    tooltip.style.top = y + 'px';

    // Yeray - Flecha guía: línea desde el diente (posición del cursor) hasta el
    // borde más cercano del tooltip, para que sea evidente a qué pieza corresponde.
    actualizarFlechaTooltip(e.clientX, e.clientY);
}

// Yeray - Dibuja la flecha guía. El punto de destino se calcula como el punto del
// rectángulo del tooltip más cercano al cursor (funciona igual sin importar si el
// tooltip terminó a la derecha, izquierda, arriba o abajo del cursor).
function actualizarFlechaTooltip(cursorX, cursorY) {
    const svg = safeGetElement('tooltip-arrow-svg');
    const linea = safeGetElement('tooltip-arrow-line');
    const tooltip = safeGetElement('holo-tooltip');
    if (!svg || !linea || !tooltip) return;

    const rect = tooltip.getBoundingClientRect();
    const destinoX = Math.max(rect.left, Math.min(cursorX, rect.right));
    const destinoY = Math.max(rect.top, Math.min(cursorY, rect.bottom));

    linea.setAttribute('x1', cursorX);
    linea.setAttribute('y1', cursorY);
    linea.setAttribute('x2', destinoX);
    linea.setAttribute('y2', destinoY);
    svg.style.display = 'block';
}

function ocultarFlechaTooltip() {
    const svg = safeGetElement('tooltip-arrow-svg');
    if (svg) svg.style.display = 'none';
}


// ═══════════════════════════════════════════════════════════════════
//  MAPEO FDI
// ═══════════════════════════════════════════════════════════════════

function toggleMapeoFDI() {
    mapeoActivo = !mapeoActivo;
    const panel = safeGetElement('mapeo-panel');
    const banner = safeGetElement('modo-mapeo-banner');
    const btn = safeGetElement('btnMapeo');

    if (!panel || !banner) return;

    if (mapeoActivo) {
        panel.classList.add('visible');
        banner.classList.add('visible');
        panel.setAttribute('aria-hidden', 'false');
        btn?.setAttribute('aria-expanded', 'true');
        if (btn) btn.textContent = '❌ Salir de Mapeo';
        generarBotonesMapeo();
        actualizarProgresoMapeo();
        panel.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    } else {
        panel.classList.remove('visible');
        banner.classList.remove('visible');
        panel.setAttribute('aria-hidden', 'true');
        btn?.setAttribute('aria-expanded', 'false');
        if (btn) btn.textContent = '🔧 Mapear FDI';
        dienteActualMapeo = null;
        safeGetElement('mapeo-current')?.classList.remove('visible');
    }
}

function resetearMapeo() {
    if (Object.keys(baseDatosTratamientos).length > 0) {
        showToast('No puedes borrar el mapeo mientras existan registros dentales.', 'warning');
        return;
    }

    openModal(safeGetElement('modalResetear'));
}

async function confirmarResetMapeo() {
    const modal = safeGetElement('modalResetear');
    const confirmButton = safeGetElement('modalResetearConfirm');
    if (Object.keys(baseDatosTratamientos).length > 0) {
        closeModal(modal);
        showToast('No puedes borrar el mapeo mientras existan registros dentales.', 'warning');
        return;
    }

    const mapeoAnterior = mapeoFDI;
    mapeoFDI = {};
    if (confirmButton) confirmButton.disabled = true;
    closeModal(modal);

    try {
        if (!await persistirEstado({ mostrarToast: false })) {
            mapeoFDI = mapeoAnterior;
            showToast('No se pudo restablecer el mapeo.', 'error');
            return;
        }

        dienteActualMapeo = null;
        safeGetElement('mapeo-current')?.classList.remove('visible');
        generarBotonesMapeo();
        actualizarProgresoMapeo();
        renderOdontogramaFDI();
        showToast('Mapeo restablecido', 'success');
    } catch (error) {
        mapeoFDI = mapeoAnterior;
        console.error('No se pudo restablecer el mapeo FDI.', error);
        showToast('No se pudo restablecer el mapeo.', 'error');
    } finally {
        if (confirmButton) confirmButton.disabled = false;
    }
}

function generarBotonesMapeo() {
    const grid = safeGetElement('mapeo-grid');
    if (!grid) return;
    grid.replaceChildren();
    Object.keys(MAPEO_FDI_PERMANENTE).forEach(num => {
        const mapeado = Object.entries(mapeoFDI).some(([instanceId, numero]) =>
            numero === num && !/^fdi-\d{2}$/.test(instanceId)
        );
        const button = document.createElement('button');
        button.className = `mapeo-btn${mapeado ? ' mapped' : ''}`;
        button.type = 'button';
        button.setAttribute('aria-pressed', String(mapeado));
        button.title = MAPEO_FDI_PERMANENTE[num];
        button.textContent = num;
        button.addEventListener('click', () => asignarFDI(num));
        grid.appendChild(button);
    });
}

async function asignarFDI(numeroFDI) {
    if (!dienteActualMapeo) {
        showToast('Primero haz clic en un diente del modelo 3D', 'warning');
        return;
    }
    if (!Object.prototype.hasOwnProperty.call(MAPEO_FDI_PERMANENTE, numeroFDI)) {
        showToast('El modelo 3D solo se puede mapear a piezas permanentes (11-48).', 'error');
        return;
    }

    const instanceId = String(dienteActualMapeo.instanceID);
    const fallbackInstanceId = `fdi-${numeroFDI}`;
    const instanciaExistente = Object.keys(mapeoFDI).find(
        mappedInstanceId => mapeoFDI[mappedInstanceId] === numeroFDI
            && mappedInstanceId !== instanceId
            && mappedInstanceId !== fallbackInstanceId
    );
    const numeroAnterior = mapeoFDI[instanceId];
    if (instanciaExistente && !numeroAnterior) {
        showToast(`El diente ${numeroFDI} ya está asignado a otra pieza.`, 'warning');
        return;
    }

    const mapeoPrevio = mapeoFDI;
    const registrosPrevios = baseDatosTratamientos;
    mapeoFDI = { ...mapeoFDI };
    baseDatosTratamientos = { ...baseDatosTratamientos };
    if (instanciaExistente) {
        mapeoFDI[instanciaExistente] = numeroAnterior;
    } else if (numeroAnterior) {
        const fallbackAnteriorId = `fdi-${numeroAnterior}`;
        const registroFallbackAnterior = baseDatosTratamientos[fallbackAnteriorId];
        if (registroFallbackAnterior && fallbackAnteriorId !== instanceId) {
            const registroNodo = baseDatosTratamientos[instanceId];
            baseDatosTratamientos[instanceId] = registroNodo
                ? {
                    ...registroNodo,
                    tratamientos: [...registroNodo.tratamientos, ...registroFallbackAnterior.tratamientos]
                        .sort((a, b) => new Date(a.fecha) - new Date(b.fecha))
                }
                : registroFallbackAnterior;
            delete baseDatosTratamientos[fallbackAnteriorId];
            delete mapeoFDI[fallbackAnteriorId];
        }
    }

    if (mapeoFDI[fallbackInstanceId] === numeroFDI && fallbackInstanceId !== instanceId) {
        const registroFallback = baseDatosTratamientos[fallbackInstanceId];
        if (registroFallback) {
            const registroNodo = baseDatosTratamientos[instanceId];
            baseDatosTratamientos[instanceId] = registroNodo
                ? {
                    ...registroNodo,
                    tratamientos: [...registroNodo.tratamientos, ...registroFallback.tratamientos]
                        .sort((a, b) => new Date(a.fecha) - new Date(b.fecha))
                }
                : registroFallback;
            delete baseDatosTratamientos[fallbackInstanceId];
        }
        delete mapeoFDI[fallbackInstanceId];
    }

    mapeoFDI[instanceId] = numeroFDI;

    const nombre = `${numeroFDI} - ${MAPEO_FDI[numeroFDI]}`;
    generarBotonesMapeo();
    actualizarProgresoMapeo();
    const current = safeGetElement('mapeo-current');
    if (current) current.classList.remove('visible');
    dienteActualMapeo = null;
    const guardado = await persistirEstado({ mostrarToast: false });
    if (!guardado) {
        mapeoFDI = mapeoPrevio;
        baseDatosTratamientos = registrosPrevios;
        generarBotonesMapeo();
        actualizarProgresoMapeo();
        showToast('No se pudo guardar el mapeo.', 'error');
        return;
    }
    renderUltimasMods();
    updateCounts();
    showToast(`Asignado: ${nombre}`, 'success');
}

function actualizarProgresoMapeo() {
    const el = safeGetElement('mapeo-progress');
    const total = Object.entries(mapeoFDI).filter(([instanceId, numero]) =>
        !/^fdi-\d{2}$/.test(instanceId) && Object.prototype.hasOwnProperty.call(MAPEO_FDI_PERMANENTE, numero)
    ).length;
    if (el) el.textContent = `Dientes permanentes mapeados: ${total} / 32`;
}

// ═══════════════════════════════════════════════════════════════════
//  INICIALIZACIÓN VISOR SKETCHFAB
// ═══════════════════════════════════════════════════════════════════

function inicializarVisor() {
    const iframe = safeGetElement('api-frame');
    if (!iframe) {
        console.error('❌ No se encontró el iframe del visor');
        return;
    }

    const loading = safeGetElement('viewerLoading');
    const error = safeGetElement('viewerError');
    const tooltip = safeGetElement('holo-tooltip');

    if (typeof window.Sketchfab !== 'function') {
        if (loading) loading.style.display = 'none';
        if (error) error.style.display = 'flex';
        console.error('No se pudo cargar la API del visor dental 3D.');
        return;
    }

    // La API debe crear y enlazar el embed. Asignar iframe.src manualmente
    // antes de init puede abrir un visor sin el canal de eventos de la API.
    // Sketchfab 1.12.1 recibe primero la versión y luego el iframe.
    const client = new Sketchfab(SKETCHFAB_API_VERSION, iframe);

    client.init(MODELO_ADULTO, {
        ui_infos: 0, ui_watermark: 0, ui_controls: 1, ui_help: 0,
        ui_settings: 0, ui_vr: 0, ui_fullscreen: 0, ui_annotations: 0, ui_stop: 0,

        success: function(api) {
            api.start();
            apiActual = api;

            // Ocultar loading cuando esté listo
            if (loading) loading.style.display = 'none';
            if (error) error.style.display = 'none';

            api.addEventListener('viewerready', function() {
                apiListo = true;

                api.getNodeMap(function(err, nodes) {
                    if (err) {
                        console.error('❌ No se pudo obtener el mapa de nodos:', err);
                        return;
                    }

                    mapaNodos = {};
                    // getNodeMap devuelve una lista de nodos. El índice del array
                    // no es el instanceID que reciben click/nodeMouseEnter.
                    Object.values(nodes || {}).forEach(node => {
                        if (node?.instanceID == null) return;

                        if (node.name) mapaNodos[node.instanceID] = node.name;

                        const nombre = (node.name || '').toLowerCase();
                        if (
                            nombre.includes('screw') ||
                            nombre.includes('implant') ||
                            nombre.includes('metal')
                        ) {
                            api.hide(node.instanceID);
                        }
                    });

                });

                // CLICK en diente
                api.addEventListener('click', function(info) {
                    // instanceID puede ser 0; solo null/undefined significa que
                    // el clic fue en el fondo y no sobre un nodo del modelo.
                    if (!info || info.instanceID == null) return;
                    const instanceID = info.instanceID;
                    const nombreNodo = obtenerNombreNodo(instanceID);

                    if (mapeoActivo) {
                        dienteActualMapeo = { instanceID, nodeName: nombreNodo };
                        const current = safeGetElement('mapeo-current');
                        current?.classList.add('visible');
                        const currentValue = safeGetElement('mapeo-current-value');
                        if (currentValue) currentValue.textContent = `${nombreNodo} (ID: ${instanceID})`;
                        return;
                    }

                    if (!mapeoFDI[instanceID]) {
                        showToast('Activa “Mapear” para asignar un número FDI a esta pieza.', 'warning');
                        return;
                    }

                    seleccionadoNodeId = instanceID;
                    seleccionadoNumeroFDI = mapeoFDI[instanceID] || null;
                    seleccionadoNombre = obtenerNombrePieza(nombreNodo, instanceID);
                    renderOdontogramaFDI();
                    abrirPanelDiagnostico();
                }, { pick: 'fast' });

                 api.addEventListener('nodeMouseEnter', function(node) {
                    if (!tooltip || !node || node.instanceID == null) return;

                    // Yeray - Filtro anti-falsos-positivos: solo se muestra el tooltip para
                    // piezas realmente mapeadas a un número FDI. La encía, la lengua u otras
                    // partes del modelo 3D reciben instanceID igual que los dientes, pero
                    // nunca se mapean a un FDI real — si el nodo no está en mapeoFDI, se
                    // ignora en vez de mostrar un "diente 64" o "362" que no existe.
                    if (!mapeoFDI[node.instanceID]) return;

                    const hoverName = obtenerNombrePieza(null, node.instanceID);
                    if (ultimoInstanceId !== node.instanceID) {
                        ultimoInstanceId = node.instanceID;
                        tooltip.innerHTML = generarTooltipContent(hoverName, node.instanceID);
                    }
                    tooltip.style.display = 'block';
                    tooltipVisible = true;
                }, { pick: 'fast' });

                api.addEventListener('nodeMouseLeave', function() {
                    if (!tooltip) return;
                    tooltip.style.display = 'none';
                    tooltipVisible = false;
                    ultimoInstanceId = null;
                    ocultarFlechaTooltip(); // Yeray - oculta también la flecha guía
                }, { pick: 'fast' });

                document.addEventListener('mousemove', function(e) {
                    if (tooltipVisible) actualizarPosicionTooltip(e);
                });
            });
        },

        error: function(err) {
            console.error('❌ Error Sketchfab:', err);
            if (loading) loading.style.display = 'none';
            if (error) error.style.display = 'block';
            showToast('Error al cargar el modelo 3D', 'error');
        }
    });
}

// Reintentar carga
function reintentarCarga() {
    const loading = safeGetElement('viewerLoading');
    const error = safeGetElement('viewerError');
    if (loading) loading.style.display = 'block';
    if (error) error.style.display = 'none';
    inicializarVisor();
}

// ═══════════════════════════════════════════════════════════════════
//  PANEL DE DIAGNÓSTICO
// ═══════════════════════════════════════════════════════════════════

function abrirPanelDiagnostico() {
    const card = safeGetElement('cardPieza');
    if (!card) return;
    card.style.display = 'block';

    const titulo = safeGetElement('piezaTitulo');
    if (titulo) titulo.textContent = `DIAGNÓSTICO: ${seleccionadoNombre}`;

    const datosPrevios = baseDatosTratamientos[seleccionadoNodeId];
    const tratamientoActual = datosPrevios && datosPrevios.tratamientos && datosPrevios.tratamientos.length > 0
        ? datosPrevios.tratamientos[datosPrevios.tratamientos.length - 1]
        : { key: '', obs: '' };

    safeGetElement('obsTa').value = tratamientoActual.obs || '';

    const estadoEl = safeGetElement('piezaEstado');
    if (tratamientoActual.key) {
        const est = ESTADOS.find(x => x.key === tratamientoActual.key) || { label: 'Estado no reconocido', color: '#64748b' };
        estadoEl.innerHTML = `<strong>Estado actual:</strong> ${escapeHtml(est.label)}`;
        estadoEl.style.background = `${est.color}22`;
        estadoEl.style.border = `1.5px solid ${est.color}`;
        estadoEl.style.color = est.color;
    } else {
        estadoEl.innerHTML = '<strong>Estado actual:</strong> Sin registrar';
        estadoEl.style.background = 'var(--bg)';
        estadoEl.style.border = '1.5px solid var(--border)';
        estadoEl.style.color = 'var(--text-muted)';
    }

    const btnsContainer = safeGetElement('estadoBtns');
    btnsContainer.innerHTML = '';
    ESTADOS.forEach(e => {
        const b = document.createElement('button');
        b.className = 'eb';
        const sel = tratamientoActual.key === e.key;
        if (sel) {
            b.className = 'eb sel';
            b.style.cssText = `border-color:${e.color}; color:${e.color}; background:${e.color}22;`;
        }
        b.innerHTML = `<span class="eb-dot" style="background:${e.color}"></span>${e.label}`;
        b.onclick = () => {
            btnsContainer.setAttribute('data-selected-key', e.key);
            Array.from(btnsContainer.children).forEach(c => c.style.cssText = '');
            b.style.cssText = `border-color:${e.color}; color:${e.color}; background:${e.color}22; border-width:2px;`;
        };
        btnsContainer.appendChild(b);
        if (sel) btnsContainer.setAttribute('data-selected-key', e.key);
    });

    renderHistorialPieza();
    card.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

function renderHistorialPieza() {
    const hist = safeGetElement('piezaHist');
    if (!hist) return;
    const datos = baseDatosTratamientos[seleccionadoNodeId];
    if (!datos || !datos.tratamientos || datos.tratamientos.length === 0) {
        hist.innerHTML = '<div style="font-size:.8rem;color:var(--text-muted);padding:8px 0;">Sin historial registrado</div>';
        return;
    }
    hist.innerHTML = datos.tratamientos.map((t, i) => {
        const est = ESTADOS.find(x => x.key === t.key) || { label: 'Estado no reconocido', color: '#64748b' };
        const esActual = i === datos.tratamientos.length - 1;
        const fecha = new Date(t.fecha).toLocaleString('es-ES', {
            day: '2-digit', month: 'short', year: 'numeric',
            hour: '2-digit', minute: '2-digit'
        });
        return `
            <div class="hist-entry ${esActual ? 'current' : ''}" role="listitem">
                <div>
                    <time class="hist-entry-date" datetime="${escapeHtml(t.fecha)}">${escapeHtml(fecha)}</time> →
                    <strong style="color:${est.color};">${escapeHtml(est.label)}</strong>
                    ${t.obs ? ' · ' + escapeHtml(t.obs) : ''}
                </div>
                ${esActual ? '<div style="font-size:.7rem;color:var(--primary);margin-top:2px;">● ACTUAL</div>' : ''}
            </div>
        `;
    }).join('');
}

function cerrarPanel() {
    safeGetElement('cardPieza').style.display = 'none';
    seleccionadoNodeId = null;
    seleccionadoNumeroFDI = null;
    renderOdontogramaFDI();
}

async function guardarRegistro() {
    const btnsContainer = safeGetElement('estadoBtns');
    const estadoKey = btnsContainer?.getAttribute('data-selected-key');
    const observacion = safeGetElement('obsTa').value.trim();

    if (!estadoKey) {
        showToast('Selecciona un estado clínico primero', 'warning');
        return;
    }
    const numeroFDISeleccionado = mapeoFDI[seleccionadoNodeId]
        || String(seleccionadoNodeId).match(/^fdi-(\d{2})$/)?.[1];
    if (!Object.prototype.hasOwnProperty.call(MAPEO_FDI, numeroFDISeleccionado)) {
        showToast('Asigna un número FDI a esta pieza antes de registrar su estado.', 'warning');
        return;
    }

    const mapeoPrevio = mapeoFDI;
    if (!mapeoFDI[seleccionadoNodeId]) {
        mapeoFDI = { ...mapeoFDI, [seleccionadoNodeId]: numeroFDISeleccionado };
    }

      // Yeray - Se agrega el nombre del profesional actual a cada registro.
    // config.profesionalNombre ya venía inyectado desde el backend (Model.ProfesionalNombre)
    // pero no se estaba guardando junto al tratamiento; ahora queda persistido con la fecha y el estado.
    const nuevo = { key: estadoKey, obs: observacion, fecha: new Date().toISOString(), profesional: config.profesionalNombre || null };
    const registroPrevio = baseDatosTratamientos[seleccionadoNodeId];
    if (!registroPrevio) {
        baseDatosTratamientos[seleccionadoNodeId] = {
            nombrePieza: seleccionadoNombre,
            tratamientos: []
        };
    }
    baseDatosTratamientos[seleccionadoNodeId].tratamientos.push(nuevo);

    renderUltimasMods();
    updateCounts();
    abrirPanelDiagnostico();
    const guardado = await persistirEstado({ mostrarToast: false });
    if (!guardado) {
        baseDatosTratamientos[seleccionadoNodeId].tratamientos.pop();
        if (!registroPrevio) delete baseDatosTratamientos[seleccionadoNodeId];
        mapeoFDI = mapeoPrevio;
        renderUltimasMods();
        updateCounts();
        abrirPanelDiagnostico();
        showToast('El cambio no se guardó. Verifica la conexión e inténtalo de nuevo.', 'error');
        return;
    }

    showToast('Historial actualizado', 'success');
}

// ═══════════════════════════════════════════════════════════════════
//  ÚLTIMAS MODIFICACIONES
// ═══════════════════════════════════════════════════════════════════

function renderUltimasMods() {
    const el = safeGetElement('ultimasMods');
    if (!el) return;

    const todos = [];

    Object.entries(baseDatosTratamientos || {}).forEach(([id, datos]) => {
        const tratamientos = Array.isArray(datos?.tratamientos)
            ? datos.tratamientos
            : [];

        tratamientos.forEach(t => {
            todos.push({
                instanceID: id,
                nombrePieza: datos?.nombrePieza || `PIEZA ${id}`,
                ...t
            });
        });
    });

    todos.sort((a, b) => new Date(b.fecha) - new Date(a.fecha));
    const recientes = todos.slice(0, 8);

    if (recientes.length === 0) {
        el.innerHTML =
            '<div style="font-size:.8rem;color:var(--text-muted);padding:6px 0;">Sin modificaciones.</div>';
        return;
    }

    el.innerHTML = recientes.map(m => {
        const est = ESTADOS.find(x => x.key === m.key) || ESTADOS[0];
        const fecha = new Date(m.fecha).toLocaleString('es-ES', {
            day: '2-digit',
            month: 'short',
            year: 'numeric',
            hour: '2-digit',
            minute: '2-digit'
        });

        return `
            <div class="mod-item" role="listitem">
                <span class="mod-num">${escapeHtml(m.nombrePieza)}</span> →
                <span class="mod-est" style="color:${est.color};">${escapeHtml(est.label)}</span> ·
                <time datetime="${escapeHtml(m.fecha)}">${escapeHtml(fecha)}</time>
            </div>
        `;
    }).join('');
}


// ═══════════════════════════════════════════════════════════════════
//  CONTADORES / STATS
// ═══════════════════════════════════════════════════════════════════

function updateCounts() {
    const piezas = Object.values(obtenerEstadosActualesPorFDI());
    let sanos = 0, caries = 0, tratados = 0;

    piezas.forEach(estado => {
        if (estado === 'sano') sanos++;
        else if (estado === 'caries') caries++;
        else tratados++;
    });

    animateCounter(safeGetElement('stat-sanos'), sanos);
    animateCounter(safeGetElement('stat-caries'), caries);
    animateCounter(safeGetElement('stat-tratamientos'), tratados);
    animateCounter(safeGetElement('stat-total'), Object.keys(MAPEO_FDI).length);
    renderOdontogramaFDI();
}

function animateCounter(el, target) {
    if (!el) return;
    let cur = parseInt(el.textContent) || 0;
    const step = Math.max(1, Math.ceil(Math.abs(target - cur) / 20));
    const dir = target > cur ? 1 : -1;
    const t = setInterval(() => {
        cur += step * dir;
        if ((dir > 0 && cur >= target) || (dir < 0 && cur <= target)) {
            cur = target;
            clearInterval(t);
        }
        el.textContent = cur;
    }, 30);
}

// ═══════════════════════════════════════════════════════════════════
//  EXPORTAR
// ═══════════════════════════════════════════════════════════════════

function exportarHistorial() {
    if (Object.keys(baseDatosTratamientos).length === 0) {
        showToast('No hay registros para exportar', 'warning');
        return;
    }
    const datos = {
        fechaExportacion: new Date().toISOString(),
        paciente: paciente,
        totalPiezas: Object.keys(baseDatosTratamientos).length,
        registros: baseDatosTratamientos,
        mapeoFDI: mapeoFDI
    };
    const blob = new Blob([JSON.stringify(datos, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `odontograma_${paciente.codigoHC}_${Date.now()}.json`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
    showToast('📥 Historial exportado', 'success');
}

// ═══════════════════════════════════════════════════════════════════
//  GUARDAR CAMBIOS
// ═══════════════════════════════════════════════════════════════════

function guardarCambios() {
    const modal = safeGetElement('modalGuardar');
    if (modal) openModal(modal);
}

async function confirmarGuardado() {
    closeModal(safeGetElement('modalGuardar'));
    const btn = safeGetElement('btnGuardar');
    const orig = btn?.innerHTML || '💾 Guardar cambios';
    if (btn) {
        btn.innerHTML = '✓ Guardando...';
        btn.disabled = true;
    }

    try {
        await persistirEstado({ mostrarToast: true });
    } finally {
        if (btn) {
            btn.innerHTML = orig;
            btn.disabled = false;
        }
    }
}

// ═══════════════════════════════════════════════════════════════════
//  MODALES
// ═══════════════════════════════════════════════════════════════════

function openModal(modalEl) {
    if (!modalEl) return;
    modalEl.classList.add('open');
    modalEl.setAttribute('aria-hidden', 'false');
    modalEl.removeAttribute('inert');
    modalEl.querySelector('.modal-close')?.focus();
    document.body.style.overflow = 'hidden';
}

function closeModal(modalEl) {
    if (!modalEl) return;
    modalEl.classList.remove('open');
    modalEl.setAttribute('aria-hidden', 'true');
    modalEl.setAttribute('inert', '');
    document.body.style.overflow = '';
}

// ═══════════════════════════════════════════════════════════════════
//  SIDEBAR MÓVIL
// ═══════════════════════════════════════════════════════════════════

const toggleSidebar = (show) => {
    const sb = safeGetElement('sidebar');
    const ov = safeGetElement('overlay');
    const hb = safeGetElement('hamburger');
    if (!sb || !ov) return;

    if (show) {
        sb.classList.add('open');
        ov.classList.add('open');
        hb?.setAttribute('aria-expanded', 'true');
    } else {
        sb.classList.remove('open');
        ov.classList.remove('open');
        hb?.setAttribute('aria-expanded', 'false');
    }
};

// ═══════════════════════════════════════════════════════════════════
//  FECHA HEADER
// ═══════════════════════════════════════════════════════════════════

function updateHeaderDate() {
    const now = new Date();
    const days = ['Domingo','Lunes','Martes','Miércoles','Jueves','Viernes','Sábado'];
    const months = ['enero','febrero','marzo','abril','mayo','junio','julio','agosto','septiembre','octubre','noviembre','diciembre'];
    const str = `${days[now.getDay()]}, ${now.getDate()} de ${months[now.getMonth()]} ${now.getFullYear()}`;
    const el = safeGetElement('headerDate');
    if (el) {
        el.textContent = str;
        el.setAttribute('datetime', now.toISOString().split('T')[0]);
    }
}

// ═══════════════════════════════════════════════════════════════════
//  SIDEBAR ACCORDION
// ═══════════════════════════════════════════════════════════════════

function initSidebarAccordion() {
    document.querySelectorAll('.nav-group-header').forEach(header => {
        const items = header.nextElementSibling;
        const arrow = header.querySelector('.nav-arrow');
        if (!items || !arrow) return;

        const setExpanded = (isExpanded) => {
            items.style.maxHeight = isExpanded ? `${items.scrollHeight}px` : '0px';
            arrow.style.transform = isExpanded ? 'rotate(0deg)' : 'rotate(-90deg)';
            header.setAttribute('aria-expanded', String(isExpanded));
        };

        setExpanded(false); // Cerrado por defecto

        const toggle = () => {
            const isExpanded = header.getAttribute('aria-expanded') === 'true';
            setExpanded(!isExpanded);
        };

        header.addEventListener('click', toggle);
        header.addEventListener('keydown', e => {
            if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); toggle(); }
        });
    });
}

// ═══════════════════════════════════════════════════════════════════
//  INIT
// ═══════════════════════════════════════════════════════════════════

function init() {
    // Sidebar
    safeGetElement('hamburger')?.addEventListener('click', () => toggleSidebar(true));
    safeGetElement('overlay')?.addEventListener('click', () => toggleSidebar(false));
    document.querySelectorAll('.nav-item').forEach(item => {
        item.addEventListener('click', () => {
            if (window.innerWidth <= 680) toggleSidebar(false);
        });
    });

    // Sidebar accordion
    initSidebarAccordion();

    // Header
    updateHeaderDate();
    const patientNameEl = safeGetElement('patientName');
    const patientHcEl = safeGetElement('patientHC');
    if (patientNameEl) patientNameEl.textContent = paciente.nombre;
    if (patientHcEl) patientHcEl.textContent = paciente.codigoHC;

    // Cargar datos
    cargarDatos();

    // Botones
    safeGetElement('btnGuardar')?.addEventListener('click', guardarCambios);

    // UI
    renderUltimasMods();
    updateCounts();

    // Visor 3D. Los controles se registran antes: si Sketchfab no carga o
    // falla, el botón Mapear FDI continúa abriendo el panel e informa el fallo.
    try {
        inicializarVisor();
    } catch (err) {
        console.error('❌ Error al inicializar el visor 3D:', err);
        safeGetElement('viewerLoading')?.style.setProperty('display', 'none');
        safeGetElement('viewerError')?.style.setProperty('display', 'block');
        showToast('No se pudo inicializar el visor 3D', 'error');
    }

    // Modal
    safeGetElement('modalGuardarClose')?.addEventListener('click', () => closeModal(safeGetElement('modalGuardar')));
    safeGetElement('modalGuardarCancel')?.addEventListener('click', () => closeModal(safeGetElement('modalGuardar')));
    safeGetElement('modalGuardarConfirm')?.addEventListener('click', confirmarGuardado);
    safeGetElement('modalGuardar')?.addEventListener('click', (e) => {
        if (e.target.id === 'modalGuardar') closeModal(e.target);
    });
    safeGetElement('modalResetearClose')?.addEventListener('click', () => closeModal(safeGetElement('modalResetear')));
    safeGetElement('modalResetearCancel')?.addEventListener('click', () => closeModal(safeGetElement('modalResetear')));
    safeGetElement('modalResetearConfirm')?.addEventListener('click', confirmarResetMapeo);
    safeGetElement('modalResetear')?.addEventListener('click', (e) => {
        if (e.target.id === 'modalResetear') closeModal(e.target);
    });

    // Escape cierra modal/sidebar
    document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape') {
            closeModal(safeGetElement('modalGuardar'));
            closeModal(safeGetElement('modalResetear'));
            toggleSidebar(false);
        }
    });
}

document.addEventListener('DOMContentLoaded', init);
