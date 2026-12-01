/* ============================================
 * SmileTrack — Módulo: Gestión de Profesionales
 * Componente: Gestión de Profesionales (st-adm-07-gestion-profesionales)
 * ============================================
 * Archivo: wwwroot/js/Gestion_De_Profesionales/st-adm-07-gestion-profesionales/app.js
 *
 * PROPÓSITO Y JUSTIFICACIÓN:
 * Administra la interfaz de gestión de odontólogos y especialistas para el Administrador.
 * Implementa arquitectura híbrida (SSR inicial + operaciones REST asíncronas) para el registro,
 * modificación de especialidades, cambio de estados operacionales y resúmenes estadísticos.
 *
 * REGLAS DE NEGOCIO Y COMPORTAMIENTO CLIENTE:
 * - Paginación asíncrona y filtrado reactivo debounced por especialidad y estado.
 * - Validación en cliente de formatos de Registro Médico, Email y Teléfono antes del envío API.
 *
 * DEPENDENCIAS TÉCNICAS:
 * - Controller: GestionProfesionalesController / ProfesionalesApiController (/api/profesionales)
 * - HTML: Views/Gestion_De_Profesionales/st-adm-07-gestion-profesionales/index.cshtml
 * ============================================ */

// ===================================================================
// 1. CONSTANTES Y CONFIGURACIÓN
// ===================================================================

/** Base URL para la API REST de profesionales */
const API_BASE_URL = '/api/profesionales';

/** Tamaño de página estándar para la paginación de la tabla */
const ITEMS_PER_PAGE = 10;

/** Mapeo de especialidades a sufijos de clases CSS de badges */
const SPECIALTY_COLOR_MAP = {
  'Odontología General': 'general',
  'Ortodoncia': 'ortodoncia',
  'Endodoncia': 'endodoncia',
  'Odontopediatría': 'pediatria',
  'Cirugía Oral': 'cirugia',
  'Periodoncia': 'periodoncia',
  'Implantología': 'implante',
  'Rehabilitación Oral': 'rehab',
};

/** Días de la semana para la configuración de horarios */
const WEEK_DAYS = [
  { key: 'Lunes', label: 'Lunes', short: 'Lun' },
  { key: 'Martes', label: 'Martes', short: 'Mar' },
  { key: 'Miercoles', label: 'Miércoles', short: 'Mié' },
  { key: 'Jueves', label: 'Jueves', short: 'Jue' },
  { key: 'Viernes', label: 'Viernes', short: 'Vie' },
  { key: 'Sabado', label: 'Sábado', short: 'Sáb' },
  { key: 'Domingo', label: 'Domingo', short: 'Dom' },
];

// ===================================================================
// 2. GESTIÓN DE ESTADO LOCAL
// ===================================================================

let currentPageIndex = 1;
let editingProfessionalId = null;
let detailProfessionalId = null;
let pendingAbsenceDecisionResolve = null;
let professionalAbsenceRecords = [];
let professionalScheduleRecords = [];
let lastFocusedElement = null;

// ===================================================================
// 3. UTILIDADES Y FORMATO DE UI
// ===================================================================

/**
 * Obtiene un elemento DOM por ID de forma segura con diagnóstico en consola.
 * @param {string} elementId - ID del elemento DOM.
 * @returns {HTMLElement|null}
 */
const getElementByIdSafe = (elementId) =>
  window.CommonUtils?.safeGetElement ? window.CommonUtils.safeGetElement(elementId) : document.getElementById(elementId);

/**
 * Retorna la clase CSS badge asociada a una especialidad.
 * @param {string} specialtyName
 * @returns {string}
 */
const getSpecialtyBadgeClass = (specialtyName) => SPECIALTY_COLOR_MAP[specialtyName] || 'general';

/**
 * Retorna la clase CSS de badge asociada al estado del profesional.
 * @param {string} statusValue
 * @returns {string}
 */
const getStatusBadgeClass = (statusValue) => {
  const statusClassMap = {
    'activo': 'badge-activo', 'Activo': 'badge-activo',
    'vacaciones': 'badge-vacaciones', 'Vacaciones': 'badge-vacaciones',
    'inactivo': 'badge-inactivo', 'Inactivo': 'badge-inactivo',
  };
  return statusClassMap[statusValue] || 'badge-inactivo';
};

/**
 * Obtiene el color de fondo para el avatar del profesional según su especialidad.
 * @param {string} specialtyName
 * @returns {string}
 */
const getAvatarColorBySpecialty = (specialtyName) => {
  const avatarColors = {
    'general':    'var(--spec-general)',
    'ortodoncia': 'var(--spec-ortodoncia)',
    'endodoncia': 'var(--spec-endodoncia)',
    'pediatria':  'var(--spec-pediatria)',
    'cirugia':    'var(--spec-cirugia)',
    'periodoncia':'var(--spec-periodoncia)',
    'implante':   'var(--spec-implante)',
    'rehab':      'var(--spec-rehab)',
  };
  return avatarColors[getSpecialtyBadgeClass(specialtyName)] || 'var(--spec-general)';
};

// ===================================================================
// 4. COMUNICACIÓN CON LA API REST
// ===================================================================

/**
 * Realiza la petición para obtener la lista paginada y filtrada de profesionales.
 * @param {Object} queryParams
 * @returns {Promise<Object>}
 */
const fetchProfessionalsApi = async (queryParams = {}) => {
  const urlParams = new URLSearchParams();
  urlParams.set('page', queryParams.page ?? 1);
  urlParams.set('pageSize', queryParams.pageSize ?? ITEMS_PER_PAGE);

  if (queryParams.search) urlParams.set('search', queryParams.search);
  if (queryParams.especialidad) urlParams.set('especialidad', queryParams.especialidad);
  if (queryParams.estado) urlParams.set('estado', queryParams.estado);

  const result = await apiRequest(`${API_BASE_URL}?${urlParams.toString()}`);
  if (!result?.success || !Array.isArray(result.data) || !result.pagination) {
    throw new Error(result?.message || 'La respuesta del servidor no contiene el listado de profesionales.');
  }

  return result;
};

/**
 * Carga los profesionales y actualiza la tabla y la paginación.
 */
const loadProfessionalsList = async () => {
  try {
    const searchKeyword = document.querySelector('#searchInput')?.value?.trim() || '';
    const selectedSpecialty = document.querySelector('#filterSpecialty')?.value || '';
    const selectedStatus = document.querySelector('#filterStatus')?.value || '';

    setTableLoadingState(true);
    const apiResponse = await fetchProfessionalsApi({
      page: currentPageIndex,
      pageSize: ITEMS_PER_PAGE,
      search: searchKeyword,
      especialidad: selectedSpecialty,
      estado: selectedStatus
    });

    renderTableFromApi(apiResponse);
    renderPaginationFromApi(apiResponse);
  } catch (error) {
    const tableBody = getElementByIdSafe('professionalsTbody');
    if (tableBody) {
      tableBody.innerHTML = `<tr><td colspan="6" style="text-align:center;padding:32px;color:var(--text-muted);">No fue posible cargar los profesionales. Intenta nuevamente.</td></tr>`;
    }
    window.ToastService?.error?.(`No fue posible cargar los profesionales: ${error.message}`);
  } finally {
    setTableLoadingState(false);
  }
};

const syncSecondarySpecialtyOptions = () => {
  const primarySelect = document.querySelector('select[name="IdEspecialidad"]');
  const secondarySelect = document.querySelector('select[name="IdsEspecialidadesSecundarias"]');
  if (!primarySelect || !secondarySelect) return;

  const primaryId = primarySelect.value;
  Array.from(secondarySelect.options).forEach(option => {
    const isPrimary = option.value !== '' && option.value === primaryId;
    option.disabled = isPrimary;
    if (isPrimary) option.selected = false;
  });
  document.querySelectorAll('#secondarySpecialtyOptions input[type="checkbox"]').forEach(checkbox => {
    const option = Array.from(secondarySelect.options).find(item => item.value === checkbox.value);
    checkbox.checked = Boolean(option?.selected);
    checkbox.disabled = checkbox.value === primaryId;
  });
  renderSelectedSpecialtyChips();
};

const renderSecondarySpecialtyOptions = (specialtyList) => {
  const optionsContainer = getElementByIdSafe('secondarySpecialtyOptions');
  const secondarySelect = document.querySelector('select[name="IdsEspecialidadesSecundarias"]');
  if (!optionsContainer || !secondarySelect) return;

  optionsContainer.replaceChildren();
  specialtyList.forEach(specialty => {
    const specialtyId = String(specialty.idEspecialidad);
    const option = Array.from(secondarySelect.options).find(item => item.value === specialtyId);
    const label = document.createElement('label');
    label.className = 'specialty-option';

    const checkbox = document.createElement('input');
    checkbox.type = 'checkbox';
    checkbox.value = specialtyId;
    checkbox.checked = Boolean(option?.selected);
    checkbox.addEventListener('change', () => {
      if (option) option.selected = checkbox.checked;
      renderSelectedSpecialtyChips();
    });

    const name = document.createElement('span');
    name.textContent = specialty.nombre;
    label.append(checkbox, name);
    optionsContainer.appendChild(label);
  });
  syncSecondarySpecialtyOptions();
};

const createSelectOption = (value, label, selected = false) => {
  const option = document.createElement('option');
  option.value = String(value ?? '');
  option.textContent = String(label ?? '');
  option.selected = selected;
  return option;
};

const renderSelectedSpecialtyChips = () => {
  const chipsContainer = getElementByIdSafe('selectedSpecialtyChips');
  const primarySelect = document.querySelector('select[name="IdEspecialidad"]');
  const secondarySelect = document.querySelector('select[name="IdsEspecialidadesSecundarias"]');
  if (!chipsContainer || !primarySelect || !secondarySelect) return;

  chipsContainer.replaceChildren();
  Array.from(secondarySelect.selectedOptions).forEach(option => {
    const chip = document.createElement('span');
    chip.className = 'specialty-chip';
    chip.append(document.createTextNode(option.text));

    const removeButton = document.createElement('button');
    removeButton.type = 'button';
    removeButton.className = 'specialty-chip-remove';
    removeButton.setAttribute('aria-label', `Quitar especialidad ${option.text}`);
    removeButton.textContent = '×';
    removeButton.addEventListener('click', () => {
      option.selected = false;
      syncSecondarySpecialtyOptions();
    });

    chip.appendChild(removeButton);
    chipsContainer.appendChild(chip);
  });
};

/**
 * Carga el catálogo de especialidades desde la API para llenar los selectores.
 */
const loadSpecialtiesCatalog = async () => {
  try {
    const apiResult = await apiRequest(`${API_BASE_URL}/especialidades`);
    if (!apiResult?.success || !Array.isArray(apiResult.data)) {
      throw new Error(apiResult?.message || 'No se pudo cargar el catálogo de especialidades.');
    }
    const specialtyList = apiResult.data;

    const filterSelect = getElementByIdSafe('filterSpecialty');
    const formSelect = document.querySelector('select[name="IdEspecialidad"]');
    const secondarySpecialtiesSelect = document.querySelector('select[name="IdsEspecialidadesSecundarias"]');

    if (filterSelect) {
      const currentSelectedValue = filterSelect.value;
      filterSelect.replaceChildren(
        createSelectOption('', 'Todas las especialidades'),
        ...specialtyList.map(item => createSelectOption(item.nombre, item.nombre))
      );
      filterSelect.value = currentSelectedValue;
    }

    if (formSelect) {
      const currentSelectedValue = formSelect.value;
      const placeholderOption = formSelect.querySelector('option[value=""]')?.cloneNode(true)
        || createSelectOption('', 'Sin especialidad');
      formSelect.replaceChildren(
        placeholderOption,
        ...specialtyList.map(item => createSelectOption(item.idEspecialidad, item.nombre))
      );
      formSelect.value = currentSelectedValue;
      formSelect.onchange = syncSecondarySpecialtyOptions;
    }

    if (secondarySpecialtiesSelect) {
      const currentSelectedValues = new Set(
        Array.from(secondarySpecialtiesSelect.selectedOptions, option => option.value)
      );
      secondarySpecialtiesSelect.replaceChildren(
        ...specialtyList.map(item =>
          createSelectOption(item.idEspecialidad, item.nombre, currentSelectedValues.has(String(item.idEspecialidad)))
        )
      );
      secondarySpecialtiesSelect.addEventListener('change', renderSelectedSpecialtyChips);
      renderSecondarySpecialtyOptions(specialtyList);
    }
    syncSecondarySpecialtyOptions();
  } catch (error) {
    console.error('Error al cargar especialidades', error);
    window.ToastService?.error?.(`No fue posible cargar las especialidades: ${error.message}`);
  }
};

/**
 * Carga los horarios de atención de un profesional específico.
 * @param {number} professionalId
 */
const loadProfessionalSchedule = async (professionalId) => {
  detailProfessionalId = Number(professionalId);
  const loadingIndicator = getElementByIdSafe('scheduleLoading');
  const statusMessageLabel = getElementByIdSafe('scheduleStatusMsg');
  if (statusMessageLabel) statusMessageLabel.textContent = '';
  if (loadingIndicator) loadingIndicator.textContent = 'Cargando horarios de atención...';

  try {
    const apiResult = await apiRequest(`${API_BASE_URL}/${detailProfessionalId}/horarios`);
    if (!apiResult?.success || !Array.isArray(apiResult.data)) {
      throw new Error(apiResult?.message || 'No se recibió una respuesta válida de horarios.');
    }
    professionalScheduleRecords = apiResult.data;
    renderScheduleDays();
  } catch (error) {
    professionalScheduleRecords = [];
    renderScheduleDays();
    if (statusMessageLabel) {
      statusMessageLabel.style.color = 'var(--danger, #dc2626)';
      statusMessageLabel.textContent = `No se pudieron cargar los horarios: ${error.message}. Un profesional sin horario registrado no recibirá citas.`;
    }
  } finally {
    if (loadingIndicator) loadingIndicator.textContent = '';
  }
};

/**
 * Carga el historial de ausencias de un profesional.
 * @param {number} professionalId
 */
const loadProfessionalAbsences = async (professionalId) => {
  detailProfessionalId = Number(professionalId);
  const loadingIndicator = getElementByIdSafe('absenceLoading');
  if (loadingIndicator) loadingIndicator.textContent = 'Cargando ausencias...';
  try {
    const apiResult = await apiRequest(`${API_BASE_URL}/${detailProfessionalId}/ausencias`);
    if (!apiResult?.success || !Array.isArray(apiResult.data)) {
      throw new Error(apiResult?.message || 'No se recibió una respuesta válida de ausencias.');
    }
    professionalAbsenceRecords = apiResult.data;
    renderAbsences();
  } catch (error) {
    professionalAbsenceRecords = [];
    const absenceListContainer = getElementByIdSafe('absenceList');
    if (absenceListContainer) absenceListContainer.textContent = `No se pudieron cargar las ausencias: ${error.message}`;
  } finally {
    if (loadingIndicator) loadingIndicator.textContent = '';
  }
};

// ===================================================================
// 5. MANIPULACIÓN DEL DOM Y RENDERIZADO DE COMPONENTES
// ===================================================================

/**
 * Crea el elemento tr para la tabla de profesionales.
 * @param {Object} professionalRecord
 * @returns {HTMLTableRowElement}
 */
const createProfessionalTableRow = (professionalRecord) => {
  const escapeHtmlUtil = window.SmileTrack?.utils?.escapeHtml || window.escapeHtml
    || ((value) => String(value ?? '').replace(/[&<>'"]/g, (character) => ({
      '&': '&amp;', '<': '&lt;', '>': '&gt;', "'": '&#39;', '"': '&quot;'
    })[character]));
  const tableRow = document.createElement('tr');
  tableRow.setAttribute('role', 'row');

  const professionalId = Number(professionalRecord.idProfesional);
  const professionalIdAttribute = Number.isSafeInteger(professionalId) && professionalId > 0
    ? String(professionalId)
    : '';
  const fullName = `${escapeHtmlUtil(professionalRecord.nombres)} ${escapeHtmlUtil(professionalRecord.apellidos)}`.trim();
  const primarySpecialty = professionalRecord.especialidades && professionalRecord.especialidades.length > 0
    ? escapeHtmlUtil(professionalRecord.especialidades[0].nombre)
    : '';

  const specialtyBadgeClass = getSpecialtyBadgeClass(primarySpecialty);
  const statusBadgeClass = getStatusBadgeClass(professionalRecord.estado);
  const avatarBgColor = getAvatarColorBySpecialty(primarySpecialty);

  const initialFirst = professionalRecord.nombres ? professionalRecord.nombres.charAt(0).toUpperCase() : '';
  const initialLast = professionalRecord.apellidos ? professionalRecord.apellidos.charAt(0).toUpperCase() : '';
  const initialsText = escapeHtmlUtil(`${initialFirst}${initialLast}`);

  const phoneText = escapeHtmlUtil(professionalRecord.telefono);
  const statusText = escapeHtmlUtil(professionalRecord.estado);
  const medicalLicense = escapeHtmlUtil(professionalRecord.registroMedico);
  const professionalCard = escapeHtmlUtil(professionalRecord.tarjetaProfesional);

  const isProfessionalActive = (statusText || '').toLowerCase() === 'activo';

  tableRow.innerHTML = `
    <td class="td-profesional">
      <div class="p-avatar" style="background:${avatarBgColor}" aria-hidden="true">${initialsText}</div>
      <span class="p-name">${fullName}</span>
    </td>
    <td><span class="badge-spec ${specialtyBadgeClass}">${primarySpecialty || '—'}</span></td>
    <td>${medicalLicense}</td>
    <td>${professionalCard || '—'}</td>
    <td>${phoneText || '—'}</td>
    <td><span class="badge-status ${statusBadgeClass}" role="status" aria-label="Estado: ${statusText}">${statusText}</span></td>
    <td>
      <div class="actions-cell">
        <button class="btn-secondary action-btn btn-view view"
                type="button"
                data-id="${professionalIdAttribute}"
                data-name="${fullName}"
                data-initials="${initialsText}"
                data-specialty="${primarySpecialty}"
                data-registry="${medicalLicense}"
                data-professional-card="${professionalCard}"
                data-phone="${phoneText}"
                data-status="${statusText}"
                data-avatar-color="${avatarBgColor}"
                data-status-class="${statusBadgeClass}"
                aria-label="Ver detalles del profesional ${fullName}"
                title="Ver detalles del profesional ${fullName}">
          <span class="material-symbols-outlined" aria-hidden="true">visibility</span> <span class="btn-text">Ver</span>
        </button>
        <button class="btn-secondary action-btn edit"
                type="button"
                data-id="${professionalIdAttribute}"
                aria-label="Editar el profesional ${fullName}"
                title="Editar profesional ${fullName}">
          <span class="material-symbols-outlined" aria-hidden="true">edit</span> <span class="btn-text">Editar</span>
        </button>
        <button class="${isProfessionalActive ? 'btn-danger' : 'btn-success'} action-btn btn-delete toggle"
                type="button"
                data-id="${professionalIdAttribute}"
                data-name="${fullName}"
                data-estado="${statusText || 'inactivo'}"
                aria-label="${isProfessionalActive ? 'Desactivar' : 'Reactivar'} el profesional ${fullName}"
                title="${isProfessionalActive ? 'Desactivar' : 'Reactivar'} profesional ${fullName}">
          <span class="material-symbols-outlined" aria-hidden="true">${isProfessionalActive ? 'block' : 'check_circle'}</span> <span class="btn-text">${isProfessionalActive ? 'Desactivar' : 'Reactivar'}</span>
        </button>
      </div>
    </td>
  `;

  return tableRow;
};

/**
 * Despliega la información del profesional en el modal de detalle.
 * @param {HTMLButtonElement} viewButton
 * @param {string} defaultAvatarBg
 * @param {string} defaultStatusClass
 */
const openProfessionalDetailView = (viewButton, defaultAvatarBg, defaultStatusClass) => {
  lastFocusedElement = viewButton instanceof HTMLElement ? viewButton : document.activeElement;
  const avatarEl = getElementByIdSafe('detailAvatar');
  const nameEl = getElementByIdSafe('detailName');
  const specialtyEl = getElementByIdSafe('detailSpecialty');
  const registryEl = getElementByIdSafe('detailRegistry');
  const professionalCardEl = getElementByIdSafe('detailProfessionalCard');
  const phoneEl = getElementByIdSafe('detailPhone');
  const statusEl = getElementByIdSafe('detailStatus');

  const avatarBgColor = viewButton.dataset.avatarColor || defaultAvatarBg;
  const statusBadgeClass = viewButton.dataset.statusClass || defaultStatusClass;

  if (avatarEl) { avatarEl.textContent = viewButton.dataset.initials || '--'; avatarEl.style.background = avatarBgColor; }
  if (nameEl) nameEl.textContent = viewButton.dataset.name || '--';
  if (specialtyEl) specialtyEl.textContent = viewButton.dataset.specialty || '--';
  if (registryEl) registryEl.textContent = viewButton.dataset.registry || '--';
  if (professionalCardEl) professionalCardEl.textContent = viewButton.dataset.professionalCard || '--';
  if (phoneEl) phoneEl.textContent = viewButton.dataset.phone || '--';
  if (statusEl) {
    statusEl.textContent = viewButton.dataset.status || '--';
    statusEl.className = `badge-status ${statusBadgeClass}`;
  }

  const modalElement = getElementByIdSafe('modalDetail');
  if (modalElement) {
    modalElement.classList.add('open');
    modalElement.setAttribute('aria-hidden', 'false');
    modalElement.removeAttribute('inert');
    document.body.style.overflow = 'hidden';
    detailProfessionalId = Number(viewButton.dataset.id);
    resetAbsenceForm();
    loadProfessionalAbsences(detailProfessionalId);
    getElementByIdSafe('modalDetailClose')?.focus();
  }
};

/**
 * Renderiza el listado de profesionales recibido de la API en el tbody.
 * @param {Object} apiResult
 */
function renderTableFromApi(apiResult) {
  const tableBody = getElementByIdSafe('professionalsTbody');
  if (!tableBody) return;

  tableBody.innerHTML = '';
  const professionalList = apiResult?.data || [];

  if (professionalList.length === 0) {
    tableBody.innerHTML = `<tr><td colspan="6" style="text-align:center;padding:32px;color:var(--text-muted);">No se encontraron profesionales con los filtros aplicados.</td></tr>`;
    return;
  }

  const fragment = document.createDocumentFragment();
  for (const professionalItem of professionalList) {
    const tableRowElement = createProfessionalTableRow(professionalItem);
    fragment.appendChild(tableRowElement);
  }
  tableBody.appendChild(fragment);
}

/**
 * Configura la indicación visual de carga en la tabla de profesionales.
 * @param {boolean} isLoading
 */
const setTableLoadingState = (isLoading) => {
  const tableElement = getElementByIdSafe('professionalsTable');
  if (tableElement) tableElement.setAttribute('aria-busy', String(isLoading));
  const paginationButtonsContainer = getElementByIdSafe('paginationButtons');
  if (paginationButtonsContainer) {
    paginationButtonsContainer.querySelectorAll('button').forEach(button => { button.disabled = isLoading; });
  }
};

/**
 * Renderiza los controles de la grilla de paginación desde la respuesta API.
 * @param {Object} apiResult
 */
const renderPaginationFromApi = (apiResult) => {
  const infoLabel = getElementByIdSafe('paginationInfo');
  const buttonsContainer = getElementByIdSafe('paginationButtons');
  if (!infoLabel || !buttonsContainer || !apiResult.pagination) return;

  const { page, pageSize, totalCount, totalPages } = apiResult.pagination;
  const rangeStart = totalCount === 0 ? 0 : (page - 1) * pageSize + 1;
  const rangeEnd = Math.min(page * pageSize, totalCount);
  const rangeStartLabel = getElementByIdSafe('paginationRangeStart');
  const rangeEndLabel = getElementByIdSafe('paginationRangeEnd');
  const totalLabel = getElementByIdSafe('paginationTotal');

  if (rangeStartLabel) rangeStartLabel.textContent = String(rangeStart);
  if (rangeEndLabel) rangeEndLabel.textContent = String(rangeEnd);
  if (totalLabel) totalLabel.textContent = String(totalCount);
  buttonsContainer.innerHTML = '';

  // Botón página anterior
  const previousButton = document.createElement('button');
  previousButton.textContent = '«';
  previousButton.setAttribute('aria-label', 'Página anterior');
  previousButton.disabled = page === 1 || totalCount === 0;
  previousButton.addEventListener('click', () => { if (page > 1) window.goToPage(page - 1); });
  buttonsContainer.appendChild(previousButton);

  // Botones numéricos
  for (let pageNumber = 1; pageNumber <= totalPages; pageNumber++) {
    const numberButton = document.createElement('button');
    numberButton.textContent = pageNumber;
    numberButton.setAttribute('aria-label', `Ir a página ${pageNumber}`);
    numberButton.setAttribute('aria-current', pageNumber === page ? 'page' : 'false');
    if (pageNumber === page) numberButton.classList.add('active');
    numberButton.addEventListener('click', () => window.goToPage(pageNumber));
    buttonsContainer.appendChild(numberButton);
  }

  // Botón página siguiente
  const nextButton = document.createElement('button');
  nextButton.textContent = '»';
  nextButton.setAttribute('aria-label', 'Página siguiente');
  nextButton.disabled = page >= totalPages || totalCount === 0;
  nextButton.addEventListener('click', () => { if (page < totalPages) window.goToPage(page + 1); });
  buttonsContainer.appendChild(nextButton);
};

/**
 * Renderiza las filas para la configuración de horarios semanales.
 */
const appendScheduleBlock = (blocksContainer, start = '', end = '') => {
  const block = document.createElement('div');
  block.className = 'schedule-block';
  block.innerHTML = `
    <label class="schedule-time-group">
      <span class="schedule-time-label">Inicio:</span>
      <input type="time" class="form-input schedule-time-start" value="${start}" required>
    </label>
    <label class="schedule-time-group">
      <span class="schedule-time-label">Fin:</span>
      <input type="time" class="form-input schedule-time-end" value="${end}" required>
    </label>
    <button type="button" class="btn-secondary schedule-remove-block" aria-label="Quitar esta franja">Quitar franja</button>
  `;
  blocksContainer.appendChild(block);
};

const renderScheduleDays = () => {
  const container = getElementByIdSafe('scheduleDaysContainer');
  if (!container) return;
  container.innerHTML = '';

  WEEK_DAYS.forEach((dayConfig) => {
    const normalizeDay = (value) => (value || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
    const existingSchedules = professionalScheduleRecords.filter(
      (schedule) => normalizeDay(schedule.diaSemana) === normalizeDay(dayConfig.key)
    );
    const isDayActive = existingSchedules.length > 0
      ? existingSchedules.some(schedule => schedule.activo)
      : (dayConfig.key !== 'Sabado' && dayConfig.key !== 'Domingo');

    const dayRowElement = document.createElement('div');
    dayRowElement.className = `schedule-row ${isDayActive ? '' : 'inactive'}`;
    dayRowElement.dataset.day = dayConfig.key;

    dayRowElement.innerHTML = `
      <div class="schedule-row-day">${dayConfig.label}</div>
      <label class="schedule-toggle">
        <input type="checkbox" class="schedule-day-active" ${isDayActive ? 'checked' : ''} data-day="${dayConfig.key}">
        <span>${isDayActive ? 'Atiende' : 'No atiende'}</span>
      </label>
      <div class="schedule-blocks"></div>
      <button type="button" class="btn-secondary schedule-add-block" ${isDayActive ? '' : 'disabled'}>Agregar franja</button>
    `;

    const activeCheckbox = dayRowElement.querySelector('.schedule-day-active');
    const labelSpanText = dayRowElement.querySelector('.schedule-toggle span');
    const blocksContainer = dayRowElement.querySelector('.schedule-blocks');
    const addBlockButton = dayRowElement.querySelector('.schedule-add-block');

    existingSchedules.forEach(schedule => appendScheduleBlock(
      blocksContainer,
      (schedule.horaInicio || '').substring(0, 5),
      (schedule.horaFin || '').substring(0, 5)
    ));
    if (isDayActive && existingSchedules.length === 0) appendScheduleBlock(blocksContainer, '08:00', '17:00');

    activeCheckbox.addEventListener('change', (e) => {
      const isChecked = e.target.checked;
      dayRowElement.classList.toggle('inactive', !isChecked);
      labelSpanText.textContent = isChecked ? 'Atiende' : 'No atiende';
      blocksContainer.querySelectorAll('input, button').forEach(element => { element.disabled = !isChecked; });
      addBlockButton.disabled = !isChecked;
    });

    addBlockButton.addEventListener('click', () => appendScheduleBlock(blocksContainer));
    blocksContainer.addEventListener('click', (event) => {
      const removeButton = event.target.closest('.schedule-remove-block');
      if (!removeButton) return;
      removeButton.closest('.schedule-block')?.remove();
    });
    container.appendChild(dayRowElement);
  });
};

/**
 * Renderiza el listado de ausencias en el tab del modal.
 */
const renderAbsences = () => {
  const absenceListContainer = getElementByIdSafe('absenceList');
  if (!absenceListContainer) return;
  absenceListContainer.replaceChildren();

  if (professionalAbsenceRecords.length === 0) {
    absenceListContainer.textContent = 'No hay ausencias registradas.';
    return;
  }

  professionalAbsenceRecords.forEach((absenceItem) => {
    const absenceItemCard = document.createElement('div');
    absenceItemCard.style.cssText = 'display:flex;justify-content:space-between;align-items:center;gap:8px;border:1px solid var(--border-color,#e5e7eb);padding:10px;border-radius:6px;';
    
    const detailsContainer = document.createElement('div');
    const typeLabel = document.createElement('strong');
    typeLabel.textContent = absenceItem.tipo || 'Ausencia';
    const dateLabel = document.createElement('small');
    dateLabel.textContent = `${absenceItem.fechaInicio} a ${absenceItem.fechaFin}`;
    detailsContainer.append(typeLabel, document.createElement('br'), dateLabel);
    if (absenceItem.observaciones) {
      const observations = document.createElement('small');
      observations.textContent = absenceItem.observaciones;
      detailsContainer.append(document.createElement('br'), observations);
    }
    
    const actionButtonsContainer = document.createElement('div');
    const editAbsenceButton = document.createElement('button');
    editAbsenceButton.type = 'button';
    editAbsenceButton.className = 'btn-secondary';
    editAbsenceButton.textContent = 'Editar';
    editAbsenceButton.addEventListener('click', () => {
      getElementByIdSafe('absenceId').value = absenceItem.idAusencia;
      getElementByIdSafe('absenceTipo').value = absenceItem.tipo || 'otro';
      getElementByIdSafe('absenceFechaInicio').value = absenceItem.fechaInicio;
      getElementByIdSafe('absenceFechaFin').value = absenceItem.fechaFin;
      getElementByIdSafe('absenceObservaciones').value = absenceItem.observaciones || '';
      getElementByIdSafe('absenceSaveButton').textContent = 'Guardar ausencia';
      getElementByIdSafe('absenceCancelEdit').hidden = false;
    });

    const deleteAbsenceButton = document.createElement('button');
    deleteAbsenceButton.type = 'button';
    deleteAbsenceButton.className = 'btn-secondary';
    deleteAbsenceButton.textContent = 'Eliminar';
    deleteAbsenceButton.addEventListener('click', async () => {
      window.ModalService?.confirm({
        title: '¿Eliminar ausencia?',
        message: 'Esta acción eliminará permanentemente el registro de ausencia del profesional y no podrá deshacerse.',
        confirmText: 'Sí, eliminar',
        cancelText: 'Cancelar',
        isDanger: true,
        onConfirm: async () => {
          try {
            const apiResult = await apiRequest(`${API_BASE_URL}/${detailProfessionalId}/ausencias/${absenceItem.idAusencia}`, { method: 'DELETE' });
            if (!apiResult?.success) {
              throw new Error(apiResult?.message || 'El servidor no pudo eliminar la ausencia.');
            }
            window.ToastService?.success(apiResult.message || 'Ausencia eliminada.');
            await loadProfessionalAbsences(detailProfessionalId);
          } catch (error) {
            window.ToastService?.error(`No se pudo eliminar la ausencia: ${error.message}`);
          }
        }
      });
    });

    actionButtonsContainer.append(editAbsenceButton, deleteAbsenceButton);
    absenceItemCard.append(detailsContainer, actionButtonsContainer);
    absenceListContainer.appendChild(absenceItemCard);
  });
};

/**
 * Anima los contadores numéricos cuando la vista viene renderizada desde el servidor (SSR).
 */
const initServerStats = () => {
  const statElements = [
    getElementByIdSafe('profesionales-stat-total') || getElementByIdSafe('metricTotal'),
    getElementByIdSafe('profesionales-stat-activos') || getElementByIdSafe('metricActives'),
    getElementByIdSafe('profesionales-stat-vacaciones') || getElementByIdSafe('metricVacations'),
    getElementByIdSafe('profesionales-stat-inactivos') || getElementByIdSafe('metricInactives'),
  ];

  statElements.forEach(targetEl => {
    if (!targetEl) return;
    const targetValue = parseInt(targetEl.getAttribute('data-target') ?? '0', 10);
    if (!isNaN(targetValue) && targetValue > 0) {
      animateCounter(targetEl, targetValue);
    } else {
      targetEl.textContent = '0';
    }
  });
};

const refreshProfessionalStats = async () => {
  const response = await apiRequest(`${API_BASE_URL}/stats`);
  const stats = response?.data;
  if (!stats) throw new Error('La respuesta de estadísticas no contiene datos.');

  [
    ['profesionales-stat-total', stats.total],
    ['profesionales-stat-activos', stats.activos],
    ['profesionales-stat-vacaciones', stats.vacaciones],
    ['profesionales-stat-inactivos', stats.inactivos],
  ].forEach(([id, value]) => {
    const element = getElementByIdSafe(id);
    if (!element || !Number.isFinite(Number(value))) return;
    element.dataset.target = String(value);
    element.textContent = String(value);
  });
};

// ===================================================================
// 6. GESTIÓN DE MODALES Y FORMULARIOS
// ===================================================================

/**
 * Resetea el formulario de ausencias a su estado por defecto.
 */
const resetAbsenceForm = () => {
  getElementByIdSafe('absenceForm')?.reset();
  const absenceIdInput = getElementByIdSafe('absenceId');
  if (absenceIdInput) absenceIdInput.value = '';
  const saveBtn = getElementByIdSafe('absenceSaveButton');
  if (saveBtn) saveBtn.textContent = 'Registrar ausencia';
  const cancelBtn = getElementByIdSafe('absenceCancelEdit');
  if (cancelBtn) cancelBtn.hidden = true;
};

/**
 * Inicializa las pestañas internas del modal de detalle.
 */
const initModalTabs = () => {
  const tabConfigs = [
    { btn: 'tabBtnGeneral', pane: 'tabPaneGeneral' },
    { btn: 'tabBtnHorarios', pane: 'tabPaneHorarios' },
    { btn: 'tabBtnAusencias', pane: 'tabPaneAusencias' },
  ];

  tabConfigs.forEach(tabItem => {
    const buttonElement = getElementByIdSafe(tabItem.btn);
    buttonElement?.addEventListener('click', () => {
      tabConfigs.forEach(otherTab => {
        getElementByIdSafe(otherTab.btn)?.classList.remove('active');
        getElementByIdSafe(otherTab.btn)?.setAttribute('aria-selected', 'false');
        getElementByIdSafe(otherTab.pane)?.classList.remove('active');
      });
      buttonElement.classList.add('active');
      buttonElement.setAttribute('aria-selected', 'true');
      getElementByIdSafe(tabItem.pane)?.classList.add('active');
    });
  });
};

/**
 * Restablece la pestaña activa del modal de detalle a 'General'.
 */
const resetModalTabs = () => {
  getElementByIdSafe('tabBtnGeneral')?.click();
};

/**
 * Abre el modal de formulario para crear o editar profesional.
 * @param {boolean} [isEditing=false]
 */
const openFormModal = (isEditing = false) => {
  lastFocusedElement = document.activeElement;

  if (!isEditing) {
    editingProfessionalId = null;
    const formElement = getElementByIdSafe('formProfessional');
    if (formElement) formElement.reset();
    syncSecondarySpecialtyOptions();
    configureAccessAccountFields(true);

    const modalTitle = getElementByIdSafe('modalFormTitle');
    if (modalTitle) modalTitle.textContent = 'Nuevo Profesional';
  }

  const modalElement = getElementByIdSafe('modalForm');
  if (modalElement) {
    modalElement.classList.add('open');
    modalElement.setAttribute('aria-hidden', 'false');
    modalElement.removeAttribute('inert');
    const firstInput = modalElement.querySelector('input:not([type="hidden"])');
    if (firstInput) firstInput.focus();
    document.body.style.overflow = 'hidden';
  }
};

const configureAccessAccountFields = (hasAccessAccount) => {
  const formElement = getElementByIdSafe('formProfessional');
  const emailInput = getElementByIdSafe('formCorreoAcceso');
  const requiredIndicator = getElementByIdSafe('formCorreoAccesoRequired');
  const accountNote = getElementByIdSafe('formCorreoAccesoHelp');
  if (!emailInput) return;

  if (formElement) formElement.dataset.hasAccessAccount = String(hasAccessAccount);
  emailInput.disabled = !hasAccessAccount;
  emailInput.required = hasAccessAccount;
  emailInput.setAttribute('aria-required', String(hasAccessAccount));
  if (!hasAccessAccount) {
    emailInput.value = '';
    window.ValidationUtils?.clearError(emailInput);
  }
  if (requiredIndicator) requiredIndicator.hidden = !hasAccessAccount;
  if (accountNote) accountNote.hidden = hasAccessAccount;
};

/**
 * Cierra el modal de formulario y retorna el foco.
 */
const closeFormModal = () => {
  const modalElement = getElementByIdSafe('modalForm');
  if (modalElement) {
    modalElement.classList.remove('open');
    modalElement.setAttribute('aria-hidden', 'true');
    modalElement.setAttribute('inert', '');
    document.body.style.overflow = '';
  }
  editingProfessionalId = null;
  if (lastFocusedElement && typeof lastFocusedElement.focus === 'function') {
    lastFocusedElement.focus();
  }
  lastFocusedElement = null;
};

/**
 * Cierra el modal de detalle y retorna el foco.
 */
const closeDetailModal = () => {
  const modalElement = getElementByIdSafe('modalDetail');
  if (modalElement) {
    modalElement.classList.remove('open');
    modalElement.setAttribute('aria-hidden', 'true');
    modalElement.setAttribute('inert', '');
    document.body.style.overflow = '';
  }
  if (lastFocusedElement && typeof lastFocusedElement.focus === 'function') {
    lastFocusedElement.focus();
  }
  lastFocusedElement = null;
};

/**
 * Despliega el modal de confirmación para cambiar el estado (desactivar/reactivar).
 * @param {number} professionalId
 * @param {string} fullName
 * @param {string} currentStatus
 */
const openConfirmToggleEstadoModal = (professionalId, fullName, currentStatus) => {
  lastFocusedElement = document.activeElement;
  const modalElement = getElementByIdSafe('modalConfirmDelete');
  const titleLabel = getElementByIdSafe('modalConfirmDeleteTitle');
  const messageLabel = getElementByIdSafe('modalConfirmDeleteMessage');
  const warningContainer = document.getElementById('modalConfirmDeleteWarning') || null;
  const hiddenIdInput = getElementByIdSafe('deleteProfesionalId');
  const hiddenEstadoInput = getElementByIdSafe('deleteProfesionalEstado');
  const confirmButton = getElementByIdSafe('modalConfirmDeleteConfirm');
  const cancelButton = getElementByIdSafe('modalConfirmDeleteCancel');

  const isActiveStatus = (currentStatus || 'activo').toLowerCase() === 'activo';

  if (titleLabel) {
    titleLabel.textContent = isActiveStatus ? 'Desactivar profesional' : 'Reactivar profesional';
  }
  if (messageLabel) {
    messageLabel.textContent = isActiveStatus
      ? `¿Estás seguro de desactivar a ${fullName}? El profesional quedará inactivo y no podrá recibir nuevas citas.`
      : `¿Estás seguro de reactivar a ${fullName}? El profesional pasará a estado activo y volverá a recibir citas.`;
  }
  if (warningContainer) {
    warningContainer.innerHTML = isActiveStatus
      ? '⚠️ El profesional pasará a estado <strong>inactivo</strong> y no podrá recibir nuevas citas. Esta operación es reversible: puedes reactivarlo desde la misma columna acciones. No es posible desactivar profesionales con citas activas pendientes.'
      : '✅ El profesional volverá a estado <strong>activo</strong> y estará disponible para agendar nuevas citas. Esta operación es reversible: puedes desactivarlo desde la misma columna acciones.';
  }
  if (cancelButton) {
    cancelButton.textContent = isActiveStatus ? 'Cancelar — no desactivar' : 'Cancelar — no reactivar';
  }
  if (confirmButton) {
    confirmButton.textContent = isActiveStatus ? 'Confirmar desactivación' : 'Confirmar reactivación';
    confirmButton.style.backgroundColor = isActiveStatus ? 'var(--red)' : 'var(--primary)';
    confirmButton.style.borderColor = isActiveStatus ? 'var(--red)' : 'var(--primary)';
    confirmButton.dataset.loadingText = isActiveStatus ? '⏳ Desactivando...' : '⏳ Reactivando...';
  }
  if (hiddenIdInput) hiddenIdInput.value = professionalId;
  if (hiddenEstadoInput) hiddenEstadoInput.value = currentStatus || 'activo';

  if (modalElement) {
    modalElement.classList.add('open');
    modalElement.setAttribute('aria-hidden', 'false');
    modalElement.removeAttribute('inert');
    document.body.style.overflow = 'hidden';
    setTimeout(() => {
      getElementByIdSafe('modalConfirmDeleteCancel')?.focus();
    }, 50);
  }
};

/**
 * Cierra el modal de confirmación de cambio de estado.
 */
const closeConfirmDeleteModal = () => {
  const modalElement = getElementByIdSafe('modalConfirmDelete');
  if (modalElement) {
    modalElement.classList.remove('open');
    modalElement.setAttribute('aria-hidden', 'true');
    modalElement.setAttribute('inert', '');
    document.body.style.overflow = '';
  }
  if (lastFocusedElement && typeof lastFocusedElement.focus === 'function') {
    lastFocusedElement.focus();
  }
  lastFocusedElement = null;
};

/**
 * Carga los datos de un profesional desde la API y llena el formulario de edición.
 * @param {number} professionalId
 */
window.editProfessional = async (professionalId, triggerButton = null) => {
  const parsedProfessionalId = Number(professionalId);
  if (!Number.isSafeInteger(parsedProfessionalId) || parsedProfessionalId <= 0) {
    window.ToastService?.error('No se pudo identificar al profesional que se desea editar.');
    return;
  }

  const originalButtonText = triggerButton?.textContent;
  if (triggerButton) {
    triggerButton.disabled = true;
    triggerButton.textContent = 'Cargando...';
  }

  try {
    const apiResult = await apiRequest(`${API_BASE_URL}/${parsedProfessionalId}`);
    const professionalData = apiResult.data;
    if (!apiResult?.success || !professionalData) {
      throw new Error(apiResult?.message || 'El servidor no devolvió los datos del profesional.');
    }

    editingProfessionalId = parsedProfessionalId;

    const setFieldValue = (fieldId, val) => {
      const fieldElement = getElementByIdSafe(fieldId);
      if (fieldElement) fieldElement.value = val ?? '';
    };

    setFieldValue('formIdProfesional', professionalData.idProfesional);
    setFieldValue('formNombres', professionalData.nombres);
    setFieldValue('formApellidos', professionalData.apellidos);
    setFieldValue('formRegistroMedico', professionalData.registroMedico);
    setFieldValue('formTarjetaProfesional', professionalData.tarjetaProfesional);
    setFieldValue('formCategoria', professionalData.categoria);
    setFieldValue('formTelefono', professionalData.telefono);
    setFieldValue('formCorreoAcceso', professionalData.correoAcceso);
    configureAccessAccountFields(Number(professionalData.idUsuario) > 0);

    const normalizedStatus = (professionalData.estado || 'activo').toLowerCase();
    const statusSelectElement = getElementByIdSafe('formStatus');
    if (statusSelectElement) {
      statusSelectElement.value = normalizedStatus;
      statusSelectElement.dataset.originalEstado = normalizedStatus;
    }
    setFieldValue('formEstado', normalizedStatus);

    const primarySpecialty = (professionalData.especialidades || [])
      .find(specialty => specialty.principal) || professionalData.especialidades?.[0];
    const primarySpecialtySelect = document.querySelector('select[name="IdEspecialidad"]');
    const secondarySpecialtiesSelect = document.querySelector('select[name="IdsEspecialidadesSecundarias"]');
    if (primarySpecialtySelect) {
      primarySpecialtySelect.value = primarySpecialty?.idEspecialidad ?? '';
    }
    if (secondarySpecialtiesSelect) {
      const primarySpecialtyId = primarySpecialty?.idEspecialidad;
      const secondarySpecialtyIds = new Set(
        (professionalData.especialidades || [])
          .filter(specialty => specialty.idEspecialidad !== primarySpecialtyId)
          .map(specialty => String(specialty.idEspecialidad))
      );
      Array.from(secondarySpecialtiesSelect.options).forEach(option => {
        option.selected = secondarySpecialtyIds.has(option.value);
      });
    }
    syncSecondarySpecialtyOptions();

    const modalTitle = getElementByIdSafe('modalFormTitle');
    if (modalTitle) modalTitle.textContent = 'Editar Profesional';

    openFormModal(true);
  } catch (error) {
    console.error('[SmileTrack][Profesionales] No se pudo abrir la edición:', error);
    window.ToastService?.error(`❌ No se pudo cargar el profesional: ${error.message}`);
  } finally {
    if (triggerButton) {
      triggerButton.disabled = false;
      triggerButton.textContent = originalButtonText;
    }
  }
};

/**
 * Valida los campos del formulario de profesional.
 * @param {HTMLFormElement} formElement
 * @returns {boolean}
 */
const validateProfessionalForm = (formElement) => {
  let isFormValid = true;

  const requiredFields = [
    { id: 'formNombres', message: 'Ingresa los nombres.' },
    { id: 'formApellidos', message: 'Ingresa los apellidos.' },
    { id: 'formRegistroMedico', message: 'Ingresa el registro médico.' },
    { id: 'formTarjetaProfesional', message: 'Ingresa la tarjeta profesional.' }
  ];
  const emailField = getElementByIdSafe('formCorreoAcceso');
  if (emailField && !emailField.disabled) {
    requiredFields.push({ id: 'formCorreoAcceso', message: 'Ingresa un correo de acceso válido.' });
  }

  if (window.ValidationUtils) {
    requiredFields.forEach(({ id }) => {
      const fieldElement = getElementByIdSafe(id);
      if (fieldElement) window.ValidationUtils.clearError(fieldElement);
    });
  }

  requiredFields.forEach(({ id, message }) => {
    const fieldElement = getElementByIdSafe(id);
    const fieldValue = fieldElement?.value.trim() || '';
    const isFieldValid = Boolean(fieldValue);

    if (!isFieldValid) {
      isFormValid = false;
      if (window.ValidationUtils && fieldElement) {
        window.ValidationUtils.showError(fieldElement, null, message);
      }
    }
  });

  if (emailField && emailField.value.trim() && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(emailField.value.trim())) {
    isFormValid = false;
    if (window.ValidationUtils) {
      window.ValidationUtils.showError(emailField, null, 'Ingresa un correo de acceso válido.');
    }
  }

  const cardField = getElementByIdSafe('formTarjetaProfesional');
  if (cardField?.value.trim() && !/^[A-Za-z0-9 .-]{3,50}$/.test(cardField.value.trim())) {
    isFormValid = false;
    window.ValidationUtils?.showError(cardField, null, 'La tarjeta profesional debe tener entre 3 y 50 caracteres válidos.');
  }

  return isFormValid;
};

/**
 * Intercepta el submit del formulario y lo envía a la API (POST o PUT).
 * @param {Event} event
 */
const saveProfessional = async (event) => {
  event.preventDefault();

  const formElement = event.currentTarget;
  const isValid = validateProfessionalForm(formElement);
  if (!isValid) {
    window.ToastService?.warning('⚠️ Completa los campos obligatorios marcados en rojo.');
    const firstInvalidField = formElement.querySelector('[aria-invalid="true"]');
    if (firstInvalidField) firstInvalidField.focus();
    return;
  }

  const getFieldValue = (fieldId) => getElementByIdSafe(fieldId)?.value?.trim() ?? '';
  const professionalId = Number(getFieldValue('formIdProfesional'));
  const isEditingMode = professionalId > 0;

  const primarySpecialtySelect = formElement.querySelector('select[name="IdEspecialidad"]');
  const secondarySpecialtiesSelect = formElement.querySelector('select[name="IdsEspecialidadesSecundarias"]');
  const primarySpecialtyId = primarySpecialtySelect ? Number(primarySpecialtySelect.value) || null : null;
  const secondarySpecialtyIds = secondarySpecialtiesSelect
    ? Array.from(secondarySpecialtiesSelect.selectedOptions)
      .map(option => Number(option.value))
      .filter(id => Number.isInteger(id) && id > 0 && id !== primarySpecialtyId)
    : [];
  if (!primarySpecialtyId && secondarySpecialtyIds.length > 0) {
    window.ToastService?.warning('Selecciona una especialidad principal antes de agregar especialidades secundarias.');
    primarySpecialtySelect?.focus();
    return;
  }
  const selectedSpecialtyIds = [...new Set(
    [primarySpecialtyId, ...secondarySpecialtyIds].filter(id => id !== null)
  )];
  const submitButton = formElement.querySelector('[type="submit"]');
  if (submitButton) { submitButton.disabled = true; submitButton.textContent = '⏳ Guardando...'; }

  const requestPayload = {
    nombres:        getFieldValue('formNombres'),
    apellidos:      getFieldValue('formApellidos'),
    registroMedico: getFieldValue('formRegistroMedico'),
    tarjetaProfesional: getFieldValue('formTarjetaProfesional'),
    categoria:      getFieldValue('formCategoria') || null,
    telefono:       getFieldValue('formTelefono')  || null,
    correoAcceso:   getElementByIdSafe('formCorreoAcceso')?.disabled
      ? null
      : getFieldValue('formCorreoAcceso'),
    idEspecialidad: primarySpecialtyId,
    especialidadesIds: selectedSpecialtyIds,
    estado:         isEditingMode ? (getElementByIdSafe('formStatus')?.value || getElementByIdSafe('formEstado')?.value || '').trim().toLowerCase() || null : null,
  };

  try {
    let apiResult;
    if (isEditingMode) {
      apiResult = await apiRequest(`${API_BASE_URL}/${professionalId}`, {
        method: 'PUT',
        body: JSON.stringify(requestPayload)
      });
    } else {
      apiResult = await apiRequest(API_BASE_URL, {
        method: 'POST',
        body: JSON.stringify(requestPayload)
      });
    }

    if (!apiResult || apiResult.success === false) {
      throw new Error(apiResult?.message || 'No fue posible guardar el profesional.');
    }

    window.ToastService?.success(`✅ ${apiResult.message || 'Profesional guardado correctamente.'}`);
    closeFormModal();
    currentPageIndex = 1;
    await loadProfessionalsList();
    try {
      await refreshProfessionalStats();
    } catch (statsError) {
      window.ToastService?.warning(
        `El profesional se guardó, pero no se pudieron actualizar las estadísticas: ${statsError.message}`
      );
    }
  } catch (error) {
    window.ToastService?.error(`❌ ${error.message}`);
  } finally {
    if (submitButton) { submitButton.disabled = false; submitButton.textContent = '💾 Guardar'; }
  }
};

/**
 * Carga el horario por defecto en la interfaz.
 */
const applyDefaultSchedule = () => {
  const dayRows = document.querySelectorAll('#scheduleDaysContainer .schedule-row');
  dayRows.forEach(row => {
    const dayKey = row.dataset.day;
    const isWeekday = dayKey !== 'Sabado' && dayKey !== 'Domingo';
    const activeCheckbox = row.querySelector('.schedule-day-active');
    const labelSpanText = row.querySelector('.schedule-toggle span');
    const blocksContainer = row.querySelector('.schedule-blocks');
    const addBlockButton = row.querySelector('.schedule-add-block');

    if (activeCheckbox) activeCheckbox.checked = isWeekday;
    if (labelSpanText) labelSpanText.textContent = isWeekday ? 'Atiende' : 'No atiende';
    row.classList.toggle('inactive', !isWeekday);
    if (blocksContainer) {
      blocksContainer.innerHTML = '';
      if (isWeekday) appendScheduleBlock(blocksContainer, '08:00', '17:00');
    }
    if (addBlockButton) addBlockButton.disabled = !isWeekday;
  });
  window.ToastService?.info?.('Horario estándar (Lun-Vie 08:00 - 17:00) cargado en el formulario. Recuerda guardar cambios.');
};

/**
 * Guarda la configuración de horarios de atención del profesional.
 * @param {Event} event
 */
const saveSchedule = async (event) => {
  event.preventDefault();
  if (!detailProfessionalId) return;

  const dayRows = document.querySelectorAll('#scheduleDaysContainer .schedule-row');
  const schedulePayload = [];

  for (const row of dayRows) {
    const dayKey = row.dataset.day;
    const isActive = row.querySelector('.schedule-day-active').checked;
    const blocks = Array.from(row.querySelectorAll('.schedule-block'));

    if (isActive) {
      if (blocks.length === 0) {
        window.ToastService?.warning?.(`Agrega al menos una franja horaria para el ${dayKey}.`);
        return;
      }
      for (const block of blocks) {
        const startTime = block.querySelector('.schedule-time-start').value;
        const endTime = block.querySelector('.schedule-time-end').value;
        if (!startTime || !endTime || endTime <= startTime) {
          window.ToastService?.warning?.(`Revisa las horas de inicio y fin de las franjas del ${dayKey}.`);
          return;
        }
        schedulePayload.push({
          day: dayKey.substring(0, 3),
          diaSemana: dayKey,
          dayFull: dayKey,
          active: true,
          start: startTime,
          end: endTime
        });
      }
    } else {
      schedulePayload.push({
        day: dayKey.substring(0, 3),
        diaSemana: dayKey,
        dayFull: dayKey,
        active: false,
        start: '',
        end: ''
      });
    }
  }

  const saveButton = getElementByIdSafe('scheduleSaveButton');
  const statusMessageLabel = getElementByIdSafe('scheduleStatusMsg');
  if (saveButton) saveButton.disabled = true;
  if (statusMessageLabel) {
    statusMessageLabel.style.color = 'var(--primary)';
    statusMessageLabel.textContent = '⏳ Guardando horarios en base de datos...';
  }

  try {
    const apiResult = await apiRequest(`${API_BASE_URL}/${detailProfessionalId}/horarios`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(schedulePayload)
    });

    window.ToastService?.success?.(apiResult?.message || 'Horarios actualizados correctamente.');
    if (statusMessageLabel) {
      statusMessageLabel.style.color = 'var(--green, #166534)';
      statusMessageLabel.textContent = '✅ Horarios guardados en base de datos.';
    }
    await loadProfessionalSchedule(detailProfessionalId);
  } catch (error) {
    window.ToastService?.error?.(`No se pudieron guardar los horarios: ${error.message}`);
    if (statusMessageLabel) {
      statusMessageLabel.style.color = 'var(--red, #b91c1c)';
      statusMessageLabel.textContent = `❌ Error: ${error.message}`;
    }
  } finally {
    if (saveButton) saveButton.disabled = false;
  }
};

/**
 * Registra o edita una ausencia del profesional.
 * @param {Event} event
 */
const saveAbsence = async (event) => {
  event.preventDefault();
  const absenceId = getElementByIdSafe('absenceId').value;
  const absencePayload = {
    tipo: getElementByIdSafe('absenceTipo').value,
    fechaInicio: getElementByIdSafe('absenceFechaInicio').value,
    fechaFin: getElementByIdSafe('absenceFechaFin').value,
    observaciones: getElementByIdSafe('absenceObservaciones').value || null
  };

  if (absencePayload.fechaFin < absencePayload.fechaInicio) {
    window.ToastService?.warning('La fecha de fin debe ser igual o posterior a la fecha de inicio.');
    return;
  }

  const submitButton = getElementByIdSafe('absenceSaveButton');
  submitButton.disabled = true;

  try {
    let apiResult;
    if (!absenceId) {
      const query = new URLSearchParams({
        fechaInicio: absencePayload.fechaInicio,
        fechaFin: absencePayload.fechaFin
      });
      const preview = await apiRequest(`${API_BASE_URL}/${detailProfessionalId}/ausencias/preview?${query}`);
      if (preview.count > 0) {
        const debeReasignar = await confirmAbsenceReassignment(preview.data || []);
        if (!debeReasignar) return;
        apiResult = await apiRequest(`${API_BASE_URL}/${detailProfessionalId}/ausencias-reasignar`, {
          method: 'POST',
          body: JSON.stringify(absencePayload)
        });
      } else {
        apiResult = await apiRequest(`${API_BASE_URL}/${detailProfessionalId}/ausencias`, {
          method: 'POST',
          body: JSON.stringify(absencePayload)
        });
      }
    } else {
      apiResult = await apiRequest(`${API_BASE_URL}/${detailProfessionalId}/ausencias/${absenceId}`, {
        method: 'PUT',
        body: JSON.stringify(absencePayload)
      });
    }
    window.ToastService?.success(apiResult.message || 'Ausencia guardada.');
    resetAbsenceForm();
    await loadProfessionalAbsences(detailProfessionalId);
  } catch (error) {
    window.ToastService?.error(`No se pudo guardar la ausencia: ${error.message}`);
  } finally {
    submitButton.disabled = false;
  }
};

const confirmAbsenceReassignment = (appointments) => {
  const modal = getElementByIdSafe('absenceConflictModal');
  const summary = getElementByIdSafe('absenceConflictSummary');
  const list = getElementByIdSafe('absenceConflictAppointments');
  if (!modal || !summary || !list) {
    throw new Error('No se pudo abrir la confirmación de citas afectadas.');
  }

  summary.textContent = `Se encontraron ${appointments.length} cita(s) que se cruzan con estas fechas:`;
  list.replaceChildren(...appointments.map(appointment => {
    const item = document.createElement('li');
    const date = new Date(appointment.fechaHora).toLocaleString();
    item.textContent = `${date} — ${appointment.paciente} — ${appointment.servicio}`;
    return item;
  }));
  modal.classList.add('open');
  modal.setAttribute('aria-hidden', 'false');
  modal.removeAttribute('inert');

  return new Promise(resolve => {
    pendingAbsenceDecisionResolve = resolve;
    getElementByIdSafe('absenceConflictContinue')?.focus();
  });
};

const resolveAbsenceReassignment = (confirmed) => {
  if (!pendingAbsenceDecisionResolve) return;
  const resolve = pendingAbsenceDecisionResolve;
  pendingAbsenceDecisionResolve = null;
  const modal = getElementByIdSafe('absenceConflictModal');
  modal?.classList.remove('open');
  modal?.setAttribute('aria-hidden', 'true');
  modal?.setAttribute('inert', '');
  resolve(confirmed);
};

// ===================================================================
// 7. EVENT LISTENERS E INICIALIZACIÓN PRINCIPAL
// ===================================================================

/**
 * Navega a una página específica de la tabla de profesionales.
 * @param {number} pageNumber
 */
window.goToPage = async (pageNumber) => {
  currentPageIndex = pageNumber;
  await loadProfessionalsList();
};

// NOTA: la apertura/cierre del sidebar móvil (hamburger + overlay + foco) y el
// accordion los gestiona shared/sidebar.js (cargado por _Layout). No duplicar
// esa lógica aquí: al enlazar dos veces los mismos elementos, el botón abre y
// no vuelve a cerrar correctamente el menú.

/**
 * Inicializa la lógica de filtrado reactivo debounced y el formulario de búsqueda.
 */
const initFiltersAPI = () => {
  const searchInputField = getElementByIdSafe('searchInput');
  const specialtyFilterSelect = getElementByIdSafe('filterSpecialty');
  const statusFilterSelect = getElementByIdSafe('filterStatus');
  const statusTabs = Array.from(document.querySelectorAll('.table-tabs [data-tab]'));
  const syncStatusTabs = () => {
    if (!statusFilterSelect) return;
    const selectedStatus = statusFilterSelect.value.toLowerCase();
    statusTabs.forEach(tab => {
      const active = (tab.dataset.tab === 'all' && !selectedStatus)
        || tab.dataset.tab === selectedStatus;
      tab.classList.toggle('active', active);
      tab.setAttribute('aria-pressed', String(active));
    });
  };

  const filterFormElement = searchInputField?.closest('form') || document.querySelector('.filters-section form');
  if (filterFormElement) {
    filterFormElement.addEventListener('submit', (e) => {
      e.preventDefault();
      currentPageIndex = 1;
      loadProfessionalsList();
    });
  }

  searchInputField?.addEventListener('input', debounce(() => {
    currentPageIndex = 1;
    loadProfessionalsList();
  }, 400));

  specialtyFilterSelect?.addEventListener('change', () => {
    currentPageIndex = 1;
    loadProfessionalsList();
  });

  statusFilterSelect?.addEventListener('change', () => {
    currentPageIndex = 1;
    syncStatusTabs();
    loadProfessionalsList();
  });

  statusTabs.forEach(tab => {
    tab.addEventListener('click', () => {
      if (!statusFilterSelect) return;
      statusFilterSelect.value = tab.dataset.tab === 'all' ? '' : tab.dataset.tab;
      statusFilterSelect.dispatchEvent(new Event('change', { bubbles: true }));
    });
  });
  syncStatusTabs();
};

/**
 * Asigna la validación visual de campos de entrada.
 */
const bindProfessionalFieldValidation = () => {
  const formElement = getElementByIdSafe('formProfessional');
  document.querySelector('select[name="IdEspecialidad"]')
    ?.addEventListener('change', syncSecondarySpecialtyOptions);
  if (!formElement) return;

  formElement.querySelectorAll('input, select').forEach((inputField) => {
    inputField.addEventListener('input', () => {
      if (inputField.id === 'formTelefono' && inputField.value.trim()) {
        const isValidPhone = (inputField.value.match(/\d/g) || []).length >= 7
          && (inputField.value.match(/\d/g) || []).length <= 15;
        if (window.ValidationUtils) {
          if (!isValidPhone) window.ValidationUtils.showError(inputField, null, 'Ingresa un teléfono válido.');
          else window.ValidationUtils.clearError(inputField);
        }
      } else if (inputField.id === 'formRegistroMedico' && inputField.value.trim()) {
        const isValidMedicalRegistry = /^[A-Za-z0-9\-\. ]{3,30}$/.test(inputField.value.trim());
        if (window.ValidationUtils) {
          if (!isValidMedicalRegistry) window.ValidationUtils.showError(inputField, null, 'Use solo letras, números y guiones.');
          else window.ValidationUtils.clearError(inputField);
        }
      } else {
        if (window.ValidationUtils && inputField.value.trim()) {
          window.ValidationUtils.clearError(inputField);
        }
      }
    });
  });
};

/**
 * Configura los event listeners para abrir, cerrar y procesar modales.
 */
const initModals = () => {
  const newProfessionalButton = getElementByIdSafe('profesionales-btn-nuevo') || getElementByIdSafe('btnNewProfessional');
  const formModalCloseButton = getElementByIdSafe('modalFormClose');
  const formModalCancelButton = getElementByIdSafe('modalFormCancel');
  const detailModalCloseButton = getElementByIdSafe('modalDetailClose');
  const detailModalCancelButton = getElementByIdSafe('modalDetailCloseBtn');
  const confirmDeleteCloseButton = getElementByIdSafe('modalConfirmDeleteClose');
  const confirmDeleteCancelButton = getElementByIdSafe('modalConfirmDeleteCancel');
  
  const formModalElement = getElementByIdSafe('modalForm');
  const detailModalElement = getElementByIdSafe('modalDetail');
  const confirmDeleteModalElement = getElementByIdSafe('modalConfirmDelete');
  const absenceConflictModal = getElementByIdSafe('absenceConflictModal');
  
  const formElement = getElementByIdSafe('formProfessional');
  const scheduleFormElement = getElementByIdSafe('scheduleForm');
  const absenceFormElement = getElementByIdSafe('absenceForm');

  newProfessionalButton?.addEventListener('click', () => openFormModal(false));

  formModalCloseButton?.addEventListener('click', closeFormModal);
  formModalCancelButton?.addEventListener('click', closeFormModal);
  detailModalCloseButton?.addEventListener('click', closeDetailModal);
  detailModalCancelButton?.addEventListener('click', closeDetailModal);
  confirmDeleteCloseButton?.addEventListener('click', closeConfirmDeleteModal);
  confirmDeleteCancelButton?.addEventListener('click', closeConfirmDeleteModal);
  getElementByIdSafe('absenceConflictClose')?.addEventListener('click', () => resolveAbsenceReassignment(false));
  getElementByIdSafe('absenceConflictCancel')?.addEventListener('click', () => resolveAbsenceReassignment(false));
  getElementByIdSafe('absenceConflictContinue')?.addEventListener('click', () => resolveAbsenceReassignment(true));

  formModalElement?.addEventListener('click', (e) => { if (e.target === e.currentTarget) closeFormModal(); });
  detailModalElement?.addEventListener('click', (e) => { if (e.target === e.currentTarget) closeDetailModal(); });
  confirmDeleteModalElement?.addEventListener('click', (e) => { if (e.target === e.currentTarget) closeConfirmDeleteModal(); });
  absenceConflictModal?.addEventListener('click', (e) => {
    if (e.target === e.currentTarget) resolveAbsenceReassignment(false);
  });

  formElement?.addEventListener('submit', saveProfessional);
  scheduleFormElement?.addEventListener('submit', saveSchedule);
  getElementByIdSafe('btnApplyDefaultSchedule')?.addEventListener('click', applyDefaultSchedule);
  absenceFormElement?.addEventListener('submit', saveAbsence);
  getElementByIdSafe('absenceCancelEdit')?.addEventListener('click', resetAbsenceForm);

  const tableBody = getElementByIdSafe('professionalsTbody');
  tableBody?.addEventListener('click', (e) => {
    const deleteButton = e.target.closest('.btn-delete[data-id]');
    if (deleteButton) {
      const id = deleteButton.getAttribute('data-id');
      const name = deleteButton.getAttribute('data-name') || 'este profesional';
      const estado = deleteButton.getAttribute('data-estado') || 'activo';
      if (id) openConfirmToggleEstadoModal(id, name, estado);
    }
  });

  tableBody?.addEventListener('click', (e) => {
    const viewButton = e.target.closest('.btn-view[data-id]');
    if (viewButton) {
      openProfessionalDetailView(viewButton, getAvatarColorBySpecialty(viewButton.dataset.specialty || ''), getStatusBadgeClass(viewButton.dataset.status || ''));
      resetModalTabs();
      const professionalId = Number(viewButton.dataset.id);
      loadProfessionalSchedule(professionalId);
    }
  });

  tableBody?.addEventListener('click', (e) => {
    const clickTarget = e.target instanceof Element ? e.target : null;
    const editButton = clickTarget?.closest('.action-btn.edit[data-id]');
    if (!editButton) return;
    e.preventDefault();
    const professionalId = Number(editButton?.dataset.id);
    if (Number.isSafeInteger(professionalId) && professionalId > 0) {
      void window.editProfessional(professionalId, editButton);
    }
  });

  const confirmToggleStatusButton = getElementByIdSafe('modalConfirmDeleteConfirm');
  confirmToggleStatusButton?.addEventListener('click', async () => {
    const hiddenIdInput = getElementByIdSafe('deleteProfesionalId');
    const hiddenEstadoInput = getElementByIdSafe('deleteProfesionalEstado');
    const professionalId = Number(hiddenIdInput?.value);
    if (!professionalId) return;

    const currentStatus = (hiddenEstadoInput?.value || 'activo').toLowerCase();
    const isCurrentlyActive = currentStatus === 'activo';

    confirmToggleStatusButton.disabled = true;
    confirmToggleStatusButton.textContent = confirmToggleStatusButton.dataset.loadingText || (isCurrentlyActive ? '⏳ Desactivando...' : '⏳ Reactivando...');

    try {
      let apiResult;
      if (isCurrentlyActive) {
        apiResult = await apiRequest(`${API_BASE_URL}/${professionalId}`, { method: 'DELETE' });
        window.ToastService?.success(`✅ ${apiResult.message || 'Profesional desactivado correctamente.'}`);
      } else {
        apiResult = await apiRequest(`${API_BASE_URL}/${professionalId}/estado`, {
          method: 'PATCH',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ estado: 'activo' })
        });
        window.ToastService?.success(`✅ ${apiResult.message || 'Profesional reactivado correctamente.'}`);
      }
      closeConfirmDeleteModal();
      window.location.reload();
    } catch (error) {
      window.ToastService?.error(`❌ ${error.message}`);
    } finally {
      confirmToggleStatusButton.disabled = false;
      confirmToggleStatusButton.textContent = isCurrentlyActive ? 'Confirmar desactivación' : 'Confirmar reactivación';
    }
  });

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') {
      if (absenceConflictModal?.classList.contains('open')) {
        e.preventDefault();
        resolveAbsenceReassignment(false);
        return;
      }
      if (formModalElement?.classList.contains('open')) { e.preventDefault(); closeFormModal(); }
      if (detailModalElement?.classList.contains('open')) { e.preventDefault(); closeDetailModal(); }
      if (confirmDeleteModalElement?.classList.contains('open')) { e.preventDefault(); closeConfirmDeleteModal(); }
    }
  });
};

/**
 * Función de inicialización principal.
 */
const init = async () => {
  initModals();
  initModalTabs();
  bindProfessionalFieldValidation();
  initFiltersAPI();

  // Cargar catálogo de especialidades para los selects del formulario.
  // Se hace ANTES de habilitar interacciones para que el form de edición
  // tenga las opciones disponibles en cuanto el usuario haga click en Editar.
  try {
    await loadSpecialtiesCatalog();
  } catch (e) {
    console.warn('[SmileTrack][Profesionales] No se pudo cargar el catálogo de especialidades:', e);
  }
  initServerStats();

  window.addEventListener('beforeunload', () => {});
};

document.addEventListener('DOMContentLoaded', init);
