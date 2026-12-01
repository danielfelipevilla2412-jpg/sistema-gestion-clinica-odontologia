(function () {
  "use strict";

  const STORAGE_KEY = "smiletrack-public-demo-v1";
  const APPOINTMENT_TIMES = ["09:00", "10:30", "11:00"];
  const VALID_SERVICES = ["Endodoncia", "Limpieza dental", "Valoración"];
  const FDI_TEETH = [
    { label: "Superior derecho", teeth: [18, 17, 16, 15, 14, 13, 12, 11] },
    { label: "Superior izquierdo", teeth: [21, 22, 23, 24, 25, 26, 27, 28] },
    { label: "Inferior derecho", teeth: [48, 47, 46, 45, 44, 43, 42, 41] },
    { label: "Inferior izquierdo", teeth: [31, 32, 33, 34, 35, 36, 37, 38] }
  ];

  const COPY = {
    es: {
      heroEyebrow: "Modo demostración — Datos ficticios",
      heroTitle: "Experimenta SmileTrack",
      heroDescription: "Descubre cómo se conectan los procesos administrativos, clínicos y financieros a través de cinco roles. Esta experiencia es una simulación local: no crea citas, historias clínicas, facturas, pagos ni tickets reales.",
      startGuided: "Iniciar recorrido guiado",
      exploreRoles: "Explorar por roles",
      fictionNotice: "El caso usa nombres, fechas y valores inventados. No representa pacientes ni indicadores de una clínica real.",
      guidedLabel: "Caso de estudio",
      guidedTitle: "Recorrido guiado",
      progressLabel: "Progreso del recorrido",
      restart: "Reiniciar demostración",
      exitDemo: "Volver al inicio",
      previous: "Anterior",
      next: "Siguiente",
      rolesLabel: "Exploración independiente",
      rolesTitle: "Conoce los cinco roles",
      backToGuided: "Volver al recorrido",
      step: "Paso {current} de {total}",
      step1Title: "Solicitar una cita",
      step1Description: "Como paciente, selecciona un servicio, una fecha y un motivo. La solicitud se guarda solo en esta pestaña.",
      step2Title: "Validar y confirmar la cita",
      step2Description: "Como recepcionista, revisa la disponibilidad ficticia. Primero comprueba el horario ocupado y luego selecciona una alternativa.",
      step3Title: "Preparar la atención",
      step3Description: "Como auxiliar, verifica los elementos de preparación de la consulta. Esta actividad no modifica registros clínicos.",
      step4Title: "Registrar la atención odontológica",
      step4Description: "Como profesional, registra una nota ficticia, explora el odontograma FDI y finaliza la atención de demostración.",
      step5Title: "Revisar la factura simulada",
      step5Description: "Consulta un valor de ejemplo en COP y registra un abono local. No se conecta a una pasarela ni genera documentos fiscales.",
      step6Title: "Consultar indicadores del caso",
      step6Description: "Como administrador, consulta el resumen de esta demostración. Las cifras no son estadísticas reales de una clínica.",
      step7Title: "Probar orientación y soporte",
      step7Description: "Consulta respuestas fijas y crea un ticket local de ejemplo. No se llama al chatbot real ni se envían correos.",
      step8Title: "Resumen del recorrido",
      stepPatient: "Paciente",
      stepReception: "Recepcionista",
      stepAssistant: "Auxiliar",
      stepProfessional: "Profesional",
      stepAdmin: "Administrador",
      stepSupport: "Chatbot y soporte",
      fictionalCase: "Caso ficticio",
      patientName: "Alejandro Martínez",
      professionalName: "Carlos Ruiz",
      requestTitle: "Solicitud de cita",
      serviceLabel: "Servicio",
      appointmentDate: "Fecha preferida",
      reasonLabel: "Motivo",
      reasonPlaceholder: "Ej.: dolor dental",
      submitRequest: "Enviar solicitud simulada",
      requestDone: "Solicitud ficticia guardada en esta sesión.",
      requiredRequest: "Selecciona una fecha válida e indica el motivo para continuar.",
      requestDetails: "Servicio: {service}. Fecha: {date}. Estado: Solicitud recibida en esta demostración.",
      dateInvalid: "La fecha debe ser hoy o posterior.",
      chooseService: "Selecciona un servicio",
      scenarioLabel: "Escenario de agenda",
      appointmentFor: "Paciente",
      dentistFor: "Profesional",
      roomFor: "Consultorio",
      timeLabel: "Horario",
      checkAvailability: "Comprobar disponibilidad",
      conflictMessage: "Conflicto simulado: 09:00 ya está ocupado en este escenario. Selecciona 10:30 u 11:00 y vuelve a comprobar.",
      availableMessage: "Horario disponible en esta simulación. Aún no se ha creado una cita real.",
      confirmAppointment: "Confirmar cita simulada",
      appointmentDone: "Cita ficticia confirmada para {date} a las {time}, en Consultorio 2.",
      needsConflict: "Primero comprueba el conflicto de 09:00 y luego verifica un horario alternativo.",
      prepTitle: "Lista de preparación",
      prepClean: "Consultorio preparado",
      prepMaterials: "Materiales de demostración disponibles",
      prepEquipment: "Equipo de trabajo verificado",
      confirmPrep: "Confirmar preparación ficticia",
      prepIncomplete: "Marca los tres elementos para completar la preparación.",
      prepDone: "Preparación simulada completa para Consultorio 2.",
      clinicalTitle: "Atención profesional — datos ficticios",
      clinicalDisclaimer: "Ejemplo académico: no es diagnóstico, recomendación clínica ni atención real.",
      clinicalNote: "Observación de demostración",
      clinicalNotePlaceholder: "Escribe una nota ficticia para el caso...",
      toothLabel: "Pieza dental FDI",
      conditionLabel: "Hallazgo de ejemplo",
      conditionOption: "Caries (simulada)",
      treatmentLabel: "Tratamiento de ejemplo",
      treatmentOption: "Endodoncia (simulada)",
      saveClinical: "Guardar nota y tratamiento simulados",
      clinicalRequired: "Escribe una observación ficticia para poder continuar.",
      clinicalSaved: "Nota, pieza {tooth} y tratamiento guardados solo en esta sesión.",
      finishConsultation: "Finalizar atención simulada",
      consultationDone: "Atención ficticia finalizada. No se actualizó ninguna historia clínica real.",
      invoiceTitle: "Factura de demostración",
      invoiceService: "Endodoncia — valor ficticio",
      invoiceTotal: "Total de ejemplo",
      paidAmount: "Pagado en la simulación",
      balance: "Saldo de ejemplo",
      paymentStatus: "Estado",
      unpaid: "Pendiente",
      partial: "Pago parcial",
      paid: "Pagada en la simulación",
      addPayment: "Registrar abono ficticio",
      finishPayment: "Completar saldo ficticio",
      paymentAdded: "Abono de {amount} registrado solo en esta sesión.",
      noPayment: "Registra un abono para completar este paso.",
      noPaymentGateway: "No se realizó ningún cobro. Estos valores solo ilustran el flujo financiero.",
      dashboardTitle: "Resumen administrativo del caso",
      demoOnlyMetrics: "Indicadores de este único caso ficticio; no son métricas de una clínica.",
      metricAppointments: "Cita confirmada",
      metricAttendance: "Atención finalizada",
      metricBalance: "Saldo ficticio",
      viewReport: "Consultar informe de ejemplo",
      reportDone: "Resumen consultado. Solo contiene el caso de demostración.",
      supportTitle: "Orientación y soporte de demostración",
      supportRole: "Consultar desde el rol",
      questionAppointment: "¿Cómo solicito una cita?",
      questionCancel: "¿Cómo puedo cancelar una cita?",
      questionInfo: "¿Cómo consulto mi información?",
      questionProblem: "Quiero reportar un problema",
      guidancePatient: "En el portal del paciente: ",
      guidanceReception: "En recepción: ",
      guidanceProfessional: "En el espacio profesional: ",
      guidanceAssistant: "En el panel operativo: ",
      guidanceAdmin: "En administración: ",
      answerAppointment: "En el sistema real, revisa las opciones de cita disponibles para tu cuenta. Este recorrido solo guarda una solicitud ficticia.",
      answerCancel: "Consulta el detalle de la cita y las acciones disponibles para su estado. Esta demostración no cancela citas reales.",
      answerInfo: "Accede únicamente a la información autorizada para tu perfil. Aquí todos los datos son inventados.",
      answerProblem: "El sistema ofrece canales de soporte y PQR. Aquí puedes crear un ticket local de ejemplo, no se envía a la clínica.",
      createTicket: "Crear ticket de demostración",
      ticketStatus: "Consultar estado del ticket",
      ticketCreated: "Ticket DEMO-001 creado solo en esta pestaña. No se envió ni se notificó a nadie.",
      ticketPending: "Aún no has creado un ticket de demostración.",
      ticketReceived: "DEMO-001 — Estado local: recibido en la demostración (no enviado).",
      chatRolePatient: "Paciente",
      chatRoleReception: "Recepcionista",
      chatRoleProfessional: "Profesional",
      chatRoleAssistant: "Auxiliar",
      chatRoleAdmin: "Administrador",
      summaryTitle: "Así avanzó el caso ficticio",
      summaryAppointment: "Solicitud registrada",
      summaryConfirmed: "Cita confirmada y disponibilidad validada",
      summaryPrepared: "Apoyo operativo preparado",
      summaryAttended: "Atención y odontograma simulados",
      summaryTreatment: "Tratamiento de ejemplo registrado",
      summaryFinance: "Gestión financiera consultada",
      summaryReport: "Indicadores del caso consultados",
      summarySupport: "Orientación y ticket local",
      summaryPayment: "Estado financiero: {status}. Saldo ficticio: {balance}.",
      restartFinal: "Reiniciar",
      exploreAnotherRole: "Explorar otro rol",
      downloadApp: "Consultar recursos",
      homepage: "Volver al homepage",
      rolePatient: "Paciente",
      rolePatientIntro: "Consulta tus citas, perfil e información vinculada a tu propia cuenta.",
      rolePatientFeature1: "Solicitar y consultar citas personales",
      rolePatientFeature2: "Consultar perfil e información autorizada",
      rolePatientFeature3: "Acceder a su historial y facturación personal",
      rolePatientAction: "Consultar estado ficticio",
      roleReception: "Recepcionista",
      roleReceptionIntro: "Apoya la operación diaria y gestiona citas y procesos de recepción.",
      roleReceptionFeature1: "Registrar pacientes y gestionar citas",
      roleReceptionFeature2: "Consultar agenda, servicios y recursos",
      roleReceptionFeature3: "Apoyar facturación, pagos y recordatorios",
      roleReceptionAction: "Comprobar horario ficticio",
      roleAssistant: "Auxiliar",
      roleAssistantIntro: "Apoya la preparación y coordinación operativa de la consulta.",
      roleAssistantFeature1: "Consultar agenda de apoyo",
      roleAssistantFeature2: "Preparar consulta y revisar estado del consultorio",
      roleAssistantFeature3: "Apoyar procedimientos según sus permisos",
      roleAssistantAction: "Completar lista de preparación",
      roleProfessional: "Profesional",
      roleProfessionalIntro: "Consulta su agenda y realiza el seguimiento clínico de sus pacientes.",
      roleProfessionalFeature1: "Consultar agenda e historia clínica autorizada",
      roleProfessionalFeature2: "Registrar atención y trabajar con odontograma FDI",
      roleProfessionalFeature3: "Dar seguimiento a tratamientos y citas",
      roleProfessionalAction: "Marcar pieza 36 de ejemplo",
      roleAdmin: "Administrador",
      roleAdminIntro: "Supervisa la configuración y operación general de SmileTrack.",
      roleAdminFeature1: "Gestionar usuarios, roles y permisos",
      roleAdminFeature2: "Supervisar citas, servicios y recursos",
      roleAdminFeature3: "Consultar reportes y facturación",
      roleAdminAction: "Consultar resumen local",
      roleResultPatient: "En este caso ficticio, la solicitud está confirmada; no se consultó información real.",
      roleResultReceptionConflict: "09:00 está ocupado en el escenario; 10:30 es una alternativa disponible.",
      roleResultReceptionAvailable: "La franja 10:30 está disponible en este escenario ficticio.",
      roleResultAssistant: "Lista de preparación completada localmente. No se modificó el estado real de un consultorio.",
      roleResultProfessional: "Pieza FDI {tooth} seleccionada para explorar el mapa ficticio; no se registra un diagnóstico.",
      roleResultAdminSingular: "Resumen local: 1 cita ficticia, 1 atención simulada, saldo ilustrativo {balance}.",
      roleResultAdminPlural: "Resumen local: 1 cita ficticia, {attendance} atenciones simuladas, saldo ilustrativo {balance}.",
      roleExploreHeading: "Exploración del rol: {role}",
      roleExplorePrompt: "Elige un rol y prueba una interacción local. No se conecta con las funciones reales.",
      modeGuided: "Recorrido guiado",
      modeExplorer: "Explorar por roles",
      stateStorageError: "El navegador no permitió guardar el progreso. La simulación sigue disponible solo mientras esta página permanezca abierta.",
      stateReset: "La demostración se reinició en esta pestaña. No se modificó información real.",
      stateLoaded: "Se restauró el progreso ficticio de esta pestaña.",
      stateCorrupt: "El progreso guardado estaba incompleto y se reinició esta demostración.",
      roleFdiUpperRight: "Superior derecho",
      roleFdiUpperLeft: "Superior izquierdo",
      roleFdiLowerRight: "Inferior derecho",
      roleFdiLowerLeft: "Inferior izquierdo",
      caseDate: "Fecha del caso",
      appointmentTime: "Hora",
      selectedTooth: "Pieza seleccionada",
      fictional: "Ficticio"
    },
    en: {
      heroEyebrow: "Demo mode — Fictional data",
      heroTitle: "Experience SmileTrack",
      heroDescription: "Discover how administrative, clinical, and financial processes connect across five roles. This is a local simulation: it creates no real appointments, clinical records, invoices, payments, or tickets.",
      startGuided: "Start guided tour",
      exploreRoles: "Explore by role",
      fictionNotice: "This case uses invented names, dates, and amounts. It does not represent real patients or clinic metrics.",
      guidedLabel: "Case study",
      guidedTitle: "Guided tour",
      progressLabel: "Tour progress",
      restart: "Restart demo",
      exitDemo: "Back to home",
      previous: "Previous",
      next: "Next",
      rolesLabel: "Independent exploration",
      rolesTitle: "Meet the five roles",
      backToGuided: "Back to guided tour",
      step: "Step {current} of {total}",
      step1Title: "Request an appointment",
      step1Description: "As a patient, select a service, date, and reason. The request is stored only in this tab.",
      step2Title: "Validate and confirm the appointment",
      step2Description: "As a receptionist, review fictional availability. First check the occupied time, then select an alternative.",
      step3Title: "Prepare the visit",
      step3Description: "As an assistant, check the visit preparation items. This activity does not change clinical records.",
      step4Title: "Record the dental visit",
      step4Description: "As a professional, record a fictional note, explore the FDI odontogram, and finish the demo visit.",
      step5Title: "Review the simulated invoice",
      step5Description: "Review an example amount in COP and record a local payment. No payment gateway or tax document is involved.",
      step6Title: "View case indicators",
      step6Description: "As an administrator, review this demo's summary. These are not real clinic statistics.",
      step7Title: "Try support guidance",
      step7Description: "Review fixed answers and create a local example ticket. The real chatbot is not called and no email is sent.",
      step8Title: "Tour summary",
      stepPatient: "Patient",
      stepReception: "Receptionist",
      stepAssistant: "Assistant",
      stepProfessional: "Professional",
      stepAdmin: "Administrator",
      stepSupport: "Chatbot and support",
      fictionalCase: "Fictional case",
      patientName: "Alejandro Martínez",
      professionalName: "Carlos Ruiz",
      requestTitle: "Appointment request",
      serviceLabel: "Service",
      appointmentDate: "Preferred date",
      reasonLabel: "Reason",
      reasonPlaceholder: "e.g. dental pain",
      submitRequest: "Send simulated request",
      requestDone: "Fictional request saved in this session.",
      requiredRequest: "Select a valid date and enter a reason to continue.",
      requestDetails: "Service: {service}. Date: {date}. Status: Request received in this demo.",
      dateInvalid: "The date must be today or later.",
      chooseService: "Select a service",
      scenarioLabel: "Schedule scenario",
      appointmentFor: "Patient",
      dentistFor: "Professional",
      roomFor: "Room",
      timeLabel: "Time slot",
      checkAvailability: "Check availability",
      conflictMessage: "Simulated conflict: 09:00 is occupied in this scenario. Select 10:30 or 11:00 and check again.",
      availableMessage: "The time is available in this simulation. No real appointment has been created.",
      confirmAppointment: "Confirm simulated appointment",
      appointmentDone: "Fictional appointment confirmed for {date} at {time}, in Room 2.",
      needsConflict: "First check the 09:00 conflict, then verify an alternative time.",
      prepTitle: "Preparation checklist",
      prepClean: "Room prepared",
      prepMaterials: "Demo materials available",
      prepEquipment: "Workstation checked",
      confirmPrep: "Confirm fictional preparation",
      prepIncomplete: "Check all three items to complete preparation.",
      prepDone: "Simulated preparation complete for Room 2.",
      clinicalTitle: "Professional visit — fictional data",
      clinicalDisclaimer: "Academic example only: not a diagnosis, clinical recommendation, or real visit.",
      clinicalNote: "Demo observation",
      clinicalNotePlaceholder: "Write a fictional note for this case...",
      toothLabel: "FDI tooth",
      conditionLabel: "Example finding",
      conditionOption: "Caries (simulated)",
      treatmentLabel: "Example treatment",
      treatmentOption: "Endodontics (simulated)",
      saveClinical: "Save simulated note and treatment",
      clinicalRequired: "Write a fictional observation to continue.",
      clinicalSaved: "Note, tooth {tooth}, and treatment saved only in this session.",
      finishConsultation: "Finish simulated visit",
      consultationDone: "Fictional visit finished. No real clinical history was updated.",
      invoiceTitle: "Demo invoice",
      invoiceService: "Endodontics — fictional amount",
      invoiceTotal: "Example total",
      paidAmount: "Paid in simulation",
      balance: "Example balance",
      paymentStatus: "Status",
      unpaid: "Pending",
      partial: "Partially paid",
      paid: "Paid in simulation",
      addPayment: "Record fictional payment",
      finishPayment: "Complete fictional balance",
      paymentAdded: "Payment of {amount} recorded only in this session.",
      noPayment: "Record a payment to complete this step.",
      noPaymentGateway: "No charge was made. These values only illustrate the financial flow.",
      dashboardTitle: "Administrative case summary",
      demoOnlyMetrics: "Indicators for this one fictional case; not clinic metrics.",
      metricAppointments: "Appointment confirmed",
      metricAttendance: "Visit finished",
      metricBalance: "Fictional balance",
      viewReport: "View example report",
      reportDone: "Summary viewed. It contains only the demo case.",
      supportTitle: "Demo guidance and support",
      supportRole: "Ask as role",
      questionAppointment: "How do I request an appointment?",
      questionCancel: "How can I cancel an appointment?",
      questionInfo: "How do I view my information?",
      questionProblem: "I want to report a problem",
      guidancePatient: "In the patient portal: ",
      guidanceReception: "At reception: ",
      guidanceProfessional: "In the professional workspace: ",
      guidanceAssistant: "In the operations panel: ",
      guidanceAdmin: "In administration: ",
      answerAppointment: "In the real system, review the appointment options available to your account. This tour stores a fictional request only.",
      answerCancel: "Review the appointment details and the actions available for its status. This demo does not cancel real appointments.",
      answerInfo: "Access only the information authorized for your profile. All data here is invented.",
      answerProblem: "The system offers support and PQR channels. Here you can create a local example ticket; it is not sent to the clinic.",
      createTicket: "Create demo ticket",
      ticketStatus: "Check ticket status",
      ticketCreated: "Ticket DEMO-001 was created only in this tab. No one was notified.",
      ticketPending: "You have not created a demo ticket yet.",
      ticketReceived: "DEMO-001 — Local status: received in the demo (not sent).",
      chatRolePatient: "Patient",
      chatRoleReception: "Receptionist",
      chatRoleProfessional: "Professional",
      chatRoleAssistant: "Assistant",
      chatRoleAdmin: "Administrator",
      summaryTitle: "Fictional case progress",
      summaryAppointment: "Request recorded",
      summaryConfirmed: "Appointment confirmed and availability checked",
      summaryPrepared: "Operational support prepared",
      summaryAttended: "Simulated visit and odontogram",
      summaryTreatment: "Example treatment recorded",
      summaryFinance: "Financial flow reviewed",
      summaryReport: "Case indicators reviewed",
      summarySupport: "Guidance and local ticket",
      summaryPayment: "Financial status: {status}. Fictional balance: {balance}.",
      restartFinal: "Restart",
      exploreAnotherRole: "Explore another role",
      downloadApp: "View resources",
      homepage: "Back to homepage",
      rolePatient: "Patient",
      rolePatientIntro: "View appointments, profile, and information linked to your own account.",
      rolePatientFeature1: "Request and view personal appointments",
      rolePatientFeature2: "View authorized profile information",
      rolePatientFeature3: "Access personal history and billing",
      rolePatientAction: "View fictional status",
      roleReception: "Receptionist",
      roleReceptionIntro: "Support daily operations and manage appointments and reception processes.",
      roleReceptionFeature1: "Register patients and manage appointments",
      roleReceptionFeature2: "Review schedules, services, and resources",
      roleReceptionFeature3: "Support billing, payments, and reminders",
      roleReceptionAction: "Check fictional time slot",
      roleAssistant: "Assistant",
      roleAssistantIntro: "Support visit preparation and operational coordination.",
      roleAssistantFeature1: "Review the support schedule",
      roleAssistantFeature2: "Prepare visits and check room status",
      roleAssistantFeature3: "Support procedures according to permissions",
      roleAssistantAction: "Complete preparation checklist",
      roleProfessional: "Professional",
      roleProfessionalIntro: "Review the schedule and provide clinical follow-up for patients.",
      roleProfessionalFeature1: "Review schedule and authorized clinical history",
      roleProfessionalFeature2: "Record visits and work with the FDI odontogram",
      roleProfessionalFeature3: "Follow up treatments and appointments",
      roleProfessionalAction: "Mark example tooth 36",
      roleAdmin: "Administrator",
      roleAdminIntro: "Oversee SmileTrack configuration and general operations.",
      roleAdminFeature1: "Manage users, roles, and permissions",
      roleAdminFeature2: "Oversee appointments, services, and resources",
      roleAdminFeature3: "Review reports and billing",
      roleAdminAction: "View local summary",
      roleResultPatient: "In this fictional case, the request is confirmed; no real information was accessed.",
      roleResultReceptionConflict: "09:00 is occupied in the scenario; 10:30 is an available alternative.",
      roleResultReceptionAvailable: "The 10:30 slot is available in this fictional scenario.",
      roleResultAssistant: "Preparation checklist completed locally. No real room status was changed.",
      roleResultProfessional: "FDI tooth {tooth} selected to explore the fictional map; no diagnosis was recorded.",
      roleResultAdminSingular: "Local summary: 1 fictional appointment, 1 simulated visit, illustrative balance {balance}.",
      roleResultAdminPlural: "Local summary: 1 fictional appointment, {attendance} simulated visits, illustrative balance {balance}.",
      roleExploreHeading: "Role exploration: {role}",
      roleExplorePrompt: "Choose a role and try a local interaction. It does not connect to real operations.",
      modeGuided: "Guided tour",
      modeExplorer: "Explore by role",
      stateStorageError: "The browser could not save progress. The simulation remains available only while this page is open.",
      stateReset: "The demo was reset in this tab. No real information was changed.",
      stateLoaded: "Fictional progress for this tab was restored.",
      stateCorrupt: "Saved progress was incomplete, so this demo was reset.",
      roleFdiUpperRight: "Upper right",
      roleFdiUpperLeft: "Upper left",
      roleFdiLowerRight: "Lower right",
      roleFdiLowerLeft: "Lower left",
      caseDate: "Case date",
      appointmentTime: "Time",
      selectedTooth: "Selected tooth",
      fictional: "Fictional"
    }
  };

  const STEPS = [
    { role: "patient", title: "step1Title", description: "step1Description" },
    { role: "reception", title: "step2Title", description: "step2Description" },
    { role: "assistant", title: "step3Title", description: "step3Description" },
    { role: "professional", title: "step4Title", description: "step4Description" },
    { role: "reception", title: "step5Title", description: "step5Description" },
    { role: "admin", title: "step6Title", description: "step6Description" },
    { role: "support", title: "step7Title", description: "step7Description" },
    { role: "admin", title: "step8Title", description: "summaryTitle" }
  ];

  const ROLE_COPY = {
    patient: { name: "rolePatient", intro: "rolePatientIntro", features: ["rolePatientFeature1", "rolePatientFeature2", "rolePatientFeature3"], action: "rolePatientAction" },
    reception: { name: "roleReception", intro: "roleReceptionIntro", features: ["roleReceptionFeature1", "roleReceptionFeature2", "roleReceptionFeature3"], action: "roleReceptionAction" },
    assistant: { name: "roleAssistant", intro: "roleAssistantIntro", features: ["roleAssistantFeature1", "roleAssistantFeature2", "roleAssistantFeature3"], action: "roleAssistantAction" },
    professional: { name: "roleProfessional", intro: "roleProfessionalIntro", features: ["roleProfessionalFeature1", "roleProfessionalFeature2", "roleProfessionalFeature3"], action: "roleProfessionalAction" },
    admin: { name: "roleAdmin", intro: "roleAdminIntro", features: ["roleAdminFeature1", "roleAdminFeature2", "roleAdminFeature3"], action: "roleAdminAction" }
  };

  const ROLE_STEP_LABELS = {
    patient: "stepPatient",
    reception: "stepReception",
    assistant: "stepAssistant",
    professional: "stepProfessional",
    admin: "stepAdmin",
    support: "stepSupport"
  };

  const SUPPORT_QUESTIONS = [
    ["appointment", "questionAppointment", "answerAppointment"],
    ["cancel", "questionCancel", "answerCancel"],
    ["info", "questionInfo", "answerInfo"],
    ["problem", "questionProblem", "answerProblem"]
  ];

  const SUPPORT_ROLES = {
    paciente: "chatRolePatient",
    recepcionista: "chatRoleReception",
    profesional: "chatRoleProfessional",
    auxiliar: "chatRoleAssistant",
    administrador: "chatRoleAdmin"
  };
  const SUPPORT_GUIDANCE = {
    paciente: "guidancePatient",
    recepcionista: "guidanceReception",
    profesional: "guidanceProfessional",
    auxiliar: "guidanceAssistant",
    administrador: "guidanceAdmin"
  };

  const root = document.querySelector(".demo-page");
  if (!root) return;

  const announcement = document.getElementById("demo-announcement");
  let mode = "guided";
  let storageAvailable = true;
  let state = createInitialState();

  function language() {
    return document.documentElement.lang === "en" ? "en" : "es";
  }

  function t(key, values) {
    const dictionary = COPY[language()];
    let value = dictionary[key] || COPY.es[key] || key;
    if (values) {
      Object.keys(values).forEach(function (name) {
        value = value.split("{" + name + "}").join(String(values[name]));
      });
    }
    return value;
  }

  function announce(message) {
    if (announcement) announcement.textContent = message;
  }

  function applyStaticCopy() {
    root.querySelectorAll("[data-demo-copy]").forEach(function (element) {
      element.textContent = t(element.getAttribute("data-demo-copy"));
    });
  }

  function localIsoDate(date) {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, "0");
    const day = String(date.getDate()).padStart(2, "0");
    return year + "-" + month + "-" + day;
  }

  function dateInTwoDays() {
    const date = new Date();
    date.setDate(date.getDate() + 2);
    return localIsoDate(date);
  }

  function isIsoDate(value) {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
    const date = new Date(value + "T12:00:00");
    return !Number.isNaN(date.getTime()) && localIsoDate(date) === value;
  }

  function createInitialState() {
    return {
      version: 1,
      currentStep: 0,
      service: "Endodoncia",
      date: dateInTwoDays(),
      reason: "Dolor dental",
      requestSubmitted: false,
      selectedTime: "09:00",
      conflictShown: false,
      availabilityChecked: false,
      appointmentConfirmed: false,
      roomReady: false,
      clinicalNote: "",
      clinicalNoteRecorded: false,
      selectedTooth: 36,
      condition: "Caries",
      treatment: "Endodoncia",
      toothMarked: false,
      treatmentRecorded: false,
      consultationFinished: false,
      paymentAmount: 0,
      reportViewed: false,
      chatRole: "paciente",
      chatHistory: [],
      chatAnswered: false,
      ticketCreated: false,
      selectedExploreRole: "patient",
      exploreResults: {},
      exploreSelectedTooth: 36
    };
  }

  function isStorageError(error) {
    return error && (error.name === "SecurityError" || error.name === "QuotaExceededError");
  }

  function disableStorage(error) {
    if (!isStorageError(error)) throw error;
    storageAvailable = false;
    announce(t("stateStorageError"));
  }

  function isStepComplete(candidate, index) {
    if (index === 0) return candidate.requestSubmitted === true;
    if (index === 1) return candidate.appointmentConfirmed === true && candidate.conflictShown === true;
    if (index === 2) return candidate.roomReady === true;
    if (index === 3) {
      return candidate.clinicalNoteRecorded === true &&
        candidate.toothMarked === true &&
        candidate.treatmentRecorded === true &&
        candidate.consultationFinished === true;
    }
    if (index === 4) return Number(candidate.paymentAmount) > 0;
    if (index === 5) return candidate.reportViewed === true;
    if (index === 6) return candidate.chatAnswered === true && candidate.ticketCreated === true;
    return index === 7;
  }

  function restoreState() {
    let serialized;
    try {
      serialized = window.sessionStorage.getItem(STORAGE_KEY);
    } catch (error) {
      disableStorage(error);
      return createInitialState();
    }

    if (!serialized) return createInitialState();

    let parsed;
    try {
      parsed = JSON.parse(serialized);
    } catch (error) {
      if (!(error instanceof SyntaxError)) throw error;
      removeStoredState();
      announce(t("stateCorrupt"));
      return createInitialState();
    }

    if (!parsed || typeof parsed !== "object" || parsed.version !== 1) {
      removeStoredState();
      announce(t("stateCorrupt"));
      return createInitialState();
    }

    const restored = createInitialState();
    const booleanFields = [
      "requestSubmitted", "conflictShown", "availabilityChecked",
      "appointmentConfirmed", "roomReady", "clinicalNoteRecorded",
      "toothMarked", "treatmentRecorded", "consultationFinished",
      "reportViewed", "chatAnswered", "ticketCreated"
    ];
    booleanFields.forEach(function (key) {
      restored[key] = parsed[key] === true;
    });
    restored.service = VALID_SERVICES.indexOf(parsed.service) >= 0 ? parsed.service : restored.service;
    if (typeof parsed.date === "string" && isIsoDate(parsed.date)) restored.date = parsed.date;
    if (typeof parsed.reason === "string") restored.reason = parsed.reason.slice(0, 120);
    if (APPOINTMENT_TIMES.indexOf(parsed.selectedTime) >= 0) restored.selectedTime = parsed.selectedTime;
    if (typeof parsed.clinicalNote === "string") restored.clinicalNote = parsed.clinicalNote.slice(0, 280);
    if (FDI_TEETH.some(function (quadrant) { return quadrant.teeth.indexOf(Number(parsed.selectedTooth)) >= 0; })) {
      restored.selectedTooth = Number(parsed.selectedTooth);
    }
    if (["Caries", "Desgaste", "Restauración"].indexOf(parsed.condition) >= 0) restored.condition = parsed.condition;
    if (["Endodoncia", "Control", "Valoración"].indexOf(parsed.treatment) >= 0) restored.treatment = parsed.treatment;
    restored.paymentAmount = [0, 150000, 450000].indexOf(Number(parsed.paymentAmount)) >= 0
      ? Number(parsed.paymentAmount)
      : 0;
    if (Object.prototype.hasOwnProperty.call(SUPPORT_ROLES, parsed.chatRole)) restored.chatRole = parsed.chatRole;
    if (Array.isArray(parsed.chatHistory)) {
      restored.chatHistory = parsed.chatHistory.filter(function (entry) {
        return entry && SUPPORT_QUESTIONS.some(function (question) { return question[0] === entry.question; });
      }).slice(-8).map(function (entry) {
        return { question: entry.question, role: Object.prototype.hasOwnProperty.call(SUPPORT_ROLES, entry.role) ? entry.role : "paciente" };
      });
    }
    if (Object.prototype.hasOwnProperty.call(ROLE_COPY, parsed.selectedExploreRole)) {
      restored.selectedExploreRole = parsed.selectedExploreRole;
    }
    if (parsed.exploreResults && typeof parsed.exploreResults === "object") {
      Object.keys(ROLE_COPY).forEach(function (role) {
        restored.exploreResults[role] = parsed.exploreResults[role] === true;
      });
    }
    if (FDI_TEETH.some(function (quadrant) { return quadrant.teeth.indexOf(Number(parsed.exploreSelectedTooth)) >= 0; })) {
      restored.exploreSelectedTooth = Number(parsed.exploreSelectedTooth);
    }

    let lastReachableStep = 0;
    while (lastReachableStep < 7 && isStepComplete(restored, lastReachableStep)) lastReachableStep += 1;
    const requestedStep = Number.isInteger(parsed.currentStep) ? parsed.currentStep : 0;
    restored.currentStep = Math.max(0, Math.min(requestedStep, lastReachableStep, 7));
    announce(t("stateLoaded"));
    return restored;
  }

  function removeStoredState() {
    if (!storageAvailable) return;
    try {
      window.sessionStorage.removeItem(STORAGE_KEY);
    } catch (error) {
      disableStorage(error);
    }
  }

  function persistState() {
    if (!storageAvailable) return;
    try {
      window.sessionStorage.setItem(STORAGE_KEY, JSON.stringify(state));
    } catch (error) {
      disableStorage(error);
    }
  }

  function escapeHtml(value) {
    return String(value).replace(/[&<>"']/g, function (character) {
      return {
        "&": "&amp;",
        "<": "&lt;",
        ">": "&gt;",
        "\"": "&quot;",
        "'": "&#39;"
      }[character];
    });
  }

  function formatCurrency(amount) {
    return "COP " + new Intl.NumberFormat(language() === "en" ? "en-CO" : "es-CO", {
      maximumFractionDigits: 0
    }).format(amount);
  }

  function formatDate(value) {
    if (!value) return "";
    const date = new Date(value + "T12:00:00");
    return new Intl.DateTimeFormat(language() === "en" ? "en-GB" : "es-CO", {
      year: "numeric",
      month: "long",
      day: "numeric"
    }).format(date);
  }

  function stepRoleName(role) {
    return t(ROLE_STEP_LABELS[role]);
  }

  function setMode(nextMode) {
    mode = nextMode;
    const guided = document.getElementById("guided-panel");
    const explorer = document.getElementById("role-explorer");
    guided.hidden = mode !== "guided";
    explorer.hidden = mode !== "explore";
    render();
  }

  function render() {
    applyStaticCopy();
    if (mode === "guided") {
      renderGuided();
    } else {
      renderExplorer();
    }
  }

  function renderGuided() {
    const index = state.currentStep;
    const step = STEPS[index];
    const progress = document.getElementById("demo-progress");
    const progressText = document.getElementById("demo-progress-text");
    const roleLabel = document.getElementById("demo-step-role");
    const stepCount = document.getElementById("demo-step-count");
    const stepTitle = document.getElementById("demo-step-title");
    const stepDescription = document.getElementById("demo-step-description");
    const widget = document.getElementById("demo-widget");
    const previous = root.querySelector('[data-action="previous"]');
    const next = root.querySelector('[data-action="next"]');

    progress.value = index + 1;
    progress.setAttribute("aria-valuetext", t("step", { current: index + 1, total: STEPS.length }));
    progressText.textContent = t("step", { current: index + 1, total: STEPS.length });
    roleLabel.textContent = stepRoleName(step.role);
    stepCount.textContent = t("step", { current: index + 1, total: STEPS.length });
    stepTitle.textContent = t(step.title);
    stepDescription.textContent = t(step.description);
    previous.disabled = index === 0;
    next.disabled = !isStepComplete(state, index) || index === STEPS.length - 1;
    next.hidden = index === STEPS.length - 1;
    widget.innerHTML = renderWidget(index);
  }

  function renderWidget(index) {
    if (index === 0) return renderRequest();
    if (index === 1) return renderScheduling();
    if (index === 2) return renderPreparation();
    if (index === 3) return renderClinical();
    if (index === 4) return renderInvoice();
    if (index === 5) return renderDashboard();
    if (index === 6) return renderSupport();
    return renderFinalSummary();
  }

  function renderRequest() {
    if (state.requestSubmitted) {
      return '<h4>' + t("requestTitle") + '</h4>' +
        '<p class="demo-case-summary">' + t("requestDetails", {
          service: escapeHtml(state.service),
          date: escapeHtml(formatDate(state.date))
        }) + '</p>' +
        '<p class="demo-result" data-state="success">' + t("requestDone") + '</p>';
    }

    const services = VALID_SERVICES.map(function (service) {
      return '<option value="' + escapeHtml(service) + '"' +
        (state.service === service ? " selected" : "") + '>' + escapeHtml(service) + '</option>';
    }).join("");

    return '<h4>' + t("requestTitle") + '</h4>' +
      '<p class="demo-simulation-callout">' + t("fictionalCase") + ': ' + t("patientName") + '</p>' +
      '<label for="demo-service">' + t("serviceLabel") + '</label>' +
      '<select id="demo-service" data-field="service">' + services + '</select>' +
      '<label for="demo-date">' + t("appointmentDate") + '</label>' +
      '<input id="demo-date" type="date" data-field="date" min="' + localIsoDate(new Date()) +
        '" value="' + escapeHtml(state.date) + '" />' +
      '<label for="demo-reason">' + t("reasonLabel") + '</label>' +
      '<input id="demo-reason" type="text" data-field="reason" maxlength="120" value="' +
        escapeHtml(state.reason) + '" placeholder="' + t("reasonPlaceholder") + '" />' +
      '<div class="demo-inline-actions"><button class="demo-button demo-button-primary" type="button" data-action="submit-request">' +
        t("submitRequest") + '</button></div>' +
      '<p class="demo-result" data-demo-result hidden></p>';
  }

  function renderScheduling() {
    if (state.appointmentConfirmed) {
      return '<h4>' + t("scenarioLabel") + '</h4>' +
        '<p class="demo-case-summary">' + t("appointmentDone", {
          date: escapeHtml(formatDate(state.date)),
          time: escapeHtml(state.selectedTime)
        }) + '</p>' +
        '<p class="demo-result" data-state="success">' + t("availableMessage") + '</p>';
    }

    const options = APPOINTMENT_TIMES.map(function (time) {
      return '<option value="' + time + '"' + (state.selectedTime === time ? " selected" : "") +
        '>' + time + (time === "09:00" ? " — " + (language() === "en" ? "occupied" : "ocupado") : "") +
        '</option>';
    }).join("");
    const result = state.availabilityChecked
      ? state.conflictShown
        ? '<p class="demo-result" data-state="success">' + t("availableMessage") + '</p>'
        : '<p class="demo-result" data-state="error">' + t("needsConflict") + '</p>'
      : state.conflictShown && state.selectedTime === "09:00"
        ? '<p class="demo-result" data-state="error">' + t("conflictMessage") + '</p>'
        : "";
    const canConfirm = state.availabilityChecked && state.selectedTime !== "09:00" && state.conflictShown;

    return '<h4>' + t("scenarioLabel") + '</h4>' +
      '<div class="demo-case-summary"><strong>' + t("appointmentFor") + ':</strong> ' + t("patientName") +
      '<br /><strong>' + t("dentistFor") + ':</strong> ' + t("professionalName") +
      '<br /><strong>' + t("roomFor") + ':</strong> Consultorio 2</div>' +
      '<label for="demo-time">' + t("timeLabel") + '</label>' +
      '<select id="demo-time" class="demo-time-select" data-field="time">' + options + '</select>' +
      '<div class="demo-inline-actions"><button class="demo-button demo-button-secondary" type="button" data-action="check-slot">' +
      t("checkAvailability") + '</button>' +
      '<button class="demo-button demo-button-primary" type="button" data-action="confirm-appointment"' +
      (canConfirm ? "" : " disabled") + '>' + t("confirmAppointment") + '</button></div>' + result;
  }

  function renderPreparation() {
    if (state.roomReady) {
      return '<h4>' + t("prepTitle") + '</h4><p class="demo-result" data-state="success">' +
        t("prepDone") + '</p>';
    }

    return '<h4>' + t("prepTitle") + '</h4>' +
      '<p class="demo-case-summary">' + t("patientName") + ' · ' + escapeHtml(formatDate(state.date)) +
      ' · Consultorio 2</p>' +
      '<ul class="demo-check-list">' +
      checkItem("prep-clean", "prepClean") +
      checkItem("prep-materials", "prepMaterials") +
      checkItem("prep-equipment", "prepEquipment") +
      '</ul>' +
      '<button class="demo-button demo-button-primary" type="button" data-action="confirm-prep">' +
      t("confirmPrep") + '</button><p class="demo-result" data-demo-result hidden></p>';
  }

  function checkItem(id, copyKey) {
    return '<li><label><input type="checkbox" data-field="prep-item" value="' + id + '" />' +
      '<span>' + t(copyKey) + '</span></label></li>';
  }

  function odontogramMarkup() {
    const labels = ["roleFdiUpperRight", "roleFdiUpperLeft", "roleFdiLowerRight", "roleFdiLowerLeft"];
    return '<div class="demo-tooth-map" role="group" aria-label="' + (language() === "en" ? "FDI odontogram" : "Odontograma FDI") + '">' +
      FDI_TEETH.map(function (quadrant, index) {
        return '<section class="demo-tooth-quadrant" aria-label="' + t(labels[index]) + '">' +
          '<h5>' + t(labels[index]) + '</h5><div class="demo-tooth-row">' +
          quadrant.teeth.map(function (tooth) {
            const selected = Number(state.selectedTooth) === tooth;
            return '<button class="demo-tooth" type="button" data-action="select-tooth" data-tooth="' +
              tooth + '" aria-label="' + (language() === "en" ? "FDI tooth " : "Pieza dental FDI ") +
              tooth + '" aria-pressed="' + String(selected) + '">' + tooth + '</button>';
          }).join("") + '</div></section>';
      }).join("") + '</div>';
  }

  function renderClinical() {
    if (state.consultationFinished) {
      return '<h4>' + t("clinicalTitle") + '</h4>' +
        '<p class="demo-result" data-state="success">' + t("consultationDone") + '</p>' +
        '<p class="demo-case-summary">' + t("selectedTooth") + ': FDI ' + state.selectedTooth +
        ' · ' + escapeHtml(state.condition) + ' · ' + escapeHtml(state.treatment) + '</p>';
    }

    const canFinish = state.clinicalNoteRecorded && state.toothMarked && state.treatmentRecorded;
    return '<h4>' + t("clinicalTitle") + '</h4>' +
      '<p class="demo-simulation-callout">' + t("clinicalDisclaimer") + '</p>' +
      '<p class="demo-case-summary">' + t("patientName") + ' · ' + t("serviceLabel") + ': ' +
      escapeHtml(state.service) + ' · ' + escapeHtml(formatDate(state.date)) + '</p>' +
      '<label for="demo-clinical-note">' + t("clinicalNote") + '</label>' +
      '<textarea id="demo-clinical-note" data-field="clinical-note" maxlength="280" placeholder="' +
      t("clinicalNotePlaceholder") + '">' + escapeHtml(state.clinicalNote) + '</textarea>' +
      '<p><strong>' + t("toothLabel") + ':</strong> FDI ' + state.selectedTooth + '</p>' +
      odontogramMarkup() +
      '<label for="demo-condition">' + t("conditionLabel") + '</label>' +
      '<select id="demo-condition" data-field="condition">' +
      option("Caries", "conditionOption", state.condition) +
      option("Desgaste", language() === "en" ? "Wear (simulated)" : "Desgaste (simulado)", state.condition) +
      option("Restauración", language() === "en" ? "Restoration (simulated)" : "Restauración (simulada)", state.condition) +
      '</select>' +
      '<label for="demo-treatment">' + t("treatmentLabel") + '</label>' +
      '<select id="demo-treatment" data-field="treatment">' +
      option("Endodoncia", "treatmentOption", state.treatment) +
      option("Control", language() === "en" ? "Follow-up (simulated)" : "Control (simulado)", state.treatment) +
      option("Valoración", language() === "en" ? "Assessment (simulated)" : "Valoración (simulada)", state.treatment) +
      '</select>' +
      '<div class="demo-inline-actions"><button class="demo-button demo-button-secondary" type="button" data-action="save-clinical"' +
      (state.clinicalNoteRecorded ? " disabled" : "") + '>' + t("saveClinical") + '</button>' +
      '<button class="demo-button demo-button-primary" type="button" data-action="finish-consultation"' +
      (canFinish ? "" : " disabled") + '>' + t("finishConsultation") + '</button></div>' +
      (state.clinicalNoteRecorded
        ? '<p class="demo-result" data-state="success">' + t("clinicalSaved", { tooth: state.selectedTooth }) + '</p>'
        : '<p class="demo-result" data-demo-result hidden></p>');
  }

  function option(value, copy, selected) {
    const label = COPY.es[copy] || copy;
    const localizedLabel = copy === "conditionOption" || copy === "treatmentOption"
      ? t(copy)
      : label;
    return '<option value="' + escapeHtml(value) + '"' + (value === selected ? " selected" : "") + '>' +
      escapeHtml(localizedLabel) + '</option>';
  }

  function renderInvoice() {
    const total = 450000;
    const balance = total - state.paymentAmount;
    const status = state.paymentAmount >= total ? t("paid") : state.paymentAmount > 0 ? t("partial") : t("unpaid");
    let actions = "";
    if (state.paymentAmount === 0) {
      actions = '<button class="demo-button demo-button-primary" type="button" data-action="add-payment">' +
        t("addPayment") + ' — ' + formatCurrency(150000) + '</button>';
    } else if (state.paymentAmount < total) {
      actions = '<button class="demo-button demo-button-primary" type="button" data-action="finish-payment">' +
        t("finishPayment") + ' — ' + formatCurrency(balance) + '</button>';
    }

    return '<h4>' + t("invoiceTitle") + '</h4>' +
      '<div class="demo-case-summary"><strong>' + t("invoiceService") + '</strong><br />' +
      t("patientName") + ' · ' + escapeHtml(formatDate(state.date)) + '</div>' +
      '<div class="demo-summary-grid">' +
      summaryItem(t("invoiceTotal"), formatCurrency(total)) +
      summaryItem(t("paidAmount"), formatCurrency(state.paymentAmount)) +
      summaryItem(t("balance"), formatCurrency(balance)) +
      summaryItem(t("paymentStatus"), status) +
      '</div>' +
      '<p class="demo-simulation-callout">' + t("noPaymentGateway") + '</p>' +
      (actions ? '<div class="demo-inline-actions">' + actions + '</div>' :
        '<p class="demo-result" data-state="success">' + t("paid") + '</p>');
  }

  function summaryItem(label, value) {
    return '<div class="demo-summary-item"><strong>' + escapeHtml(value) +
      '</strong><span>' + escapeHtml(label) + '</span></div>';
  }

  function renderDashboard() {
    return '<h4>' + t("dashboardTitle") + '</h4>' +
      '<p class="demo-simulation-callout">' + t("demoOnlyMetrics") + '</p>' +
      '<div class="demo-metric-grid">' +
      summaryItem(t("metricAppointments"), state.appointmentConfirmed ? "1" : "0") +
      summaryItem(t("metricAttendance"), state.consultationFinished ? "1" : "0") +
      summaryItem(t("metricBalance"), formatCurrency(450000 - state.paymentAmount)) +
      '</div>' +
      '<button class="demo-button demo-button-primary" type="button" data-action="view-report"' +
      (state.reportViewed ? " disabled" : "") + '>' + t("viewReport") + '</button>' +
      (state.reportViewed ? '<p class="demo-result" data-state="success">' + t("reportDone") + '</p>' : "");
  }

  function renderSupport() {
    const roleOptions = Object.keys(SUPPORT_ROLES).map(function (role) {
      return '<option value="' + role + '"' + (state.chatRole === role ? " selected" : "") + '>' +
        t(SUPPORT_ROLES[role]) + '</option>';
    }).join("");
    const questions = SUPPORT_QUESTIONS.map(function (question) {
      return '<button class="demo-button demo-button-secondary" type="button" data-action="ask-question" data-question="' +
        question[0] + '">' + t(question[1]) + '</button>';
    }).join("");
    const history = state.chatHistory.map(function (entry) {
      const question = SUPPORT_QUESTIONS.find(function (item) { return item[0] === entry.question; });
      if (!question) return "";
      return '<div class="demo-case-summary"><strong>' + t(SUPPORT_ROLES[entry.role]) + ':</strong> ' +
        t(question[1]) + '<br /><strong>' + t("stepSupport") + ':</strong> ' +
        t(SUPPORT_GUIDANCE[entry.role]) + t(question[2]) + '</div>';
    }).join("");
    const ticketStatus = state.ticketCreated
      ? '<p class="demo-result" data-state="success">' + t("ticketReceived") + '</p>'
      : '<p class="demo-result" data-demo-result hidden></p>';

    return '<h4>' + t("supportTitle") + '</h4>' +
      '<label for="demo-chat-role">' + t("supportRole") + '</label>' +
      '<select id="demo-chat-role" data-field="chat-role">' + roleOptions + '</select>' +
      '<div class="demo-support-questions">' + questions + '</div>' + history +
      '<div class="demo-inline-actions">' +
      '<button class="demo-button demo-button-primary" type="button" data-action="create-ticket"' +
      (state.ticketCreated ? " disabled" : "") + '>' + t("createTicket") + '</button>' +
      '<button class="demo-button demo-button-secondary" type="button" data-action="ticket-status">' +
      t("ticketStatus") + '</button></div>' + ticketStatus;
  }

  function renderFinalSummary() {
    const completed = [
      [state.requestSubmitted, "summaryAppointment"],
      [state.appointmentConfirmed && state.conflictShown, "summaryConfirmed"],
      [state.roomReady, "summaryPrepared"],
      [state.consultationFinished && state.toothMarked, "summaryAttended"],
      [state.treatmentRecorded, "summaryTreatment"],
      [state.paymentAmount > 0, "summaryFinance"],
      [state.reportViewed, "summaryReport"],
      [state.chatAnswered && state.ticketCreated, "summarySupport"]
    ].filter(function (item) { return item[0]; });
    const status = state.paymentAmount >= 450000 ? t("paid") : t("partial");
    const balance = formatCurrency(450000 - state.paymentAmount);

    return '<h4>' + t("summaryTitle") + '</h4>' +
      '<p class="demo-case-summary">' + t("patientName") + ' · ' + t("professionalName") +
      ' · FDI ' + state.selectedTooth + ' · ' + escapeHtml(formatDate(state.date)) + '</p>' +
      '<ul class="demo-check-list">' + completed.map(function (item) {
        return '<li><span aria-hidden="true">✓</span> ' + t(item[1]) + '</li>';
      }).join("") + '</ul>' +
      '<p class="demo-simulation-callout">' + t("summaryPayment", {
        status: status,
        balance: balance
      }) + '</p>' +
      '<div class="demo-inline-actions">' +
      '<button class="demo-button demo-button-secondary" type="button" data-action="restart">' +
      t("restartFinal") + '</button>' +
      '<button class="demo-button demo-button-secondary" type="button" data-action="show-explorer">' +
      t("exploreAnotherRole") + '</button>' +
      '<a class="demo-button demo-button-primary" href="/#descargas">' + t("downloadApp") + '</a>' +
      '<a class="demo-text-link" href="/">' + t("homepage") + '</a>' +
      '</div>';
  }

  function renderExplorer() {
    const cards = document.getElementById("demo-role-cards");
    const detail = document.getElementById("demo-role-detail");
    cards.innerHTML = Object.keys(ROLE_COPY).map(function (role) {
      const copy = ROLE_COPY[role];
      return '<button class="demo-role-card" type="button" data-action="choose-role" data-role="' + role +
        '" aria-pressed="' + String(state.selectedExploreRole === role) + '">' +
        '<strong>' + t(copy.name) + '</strong><span>' + t(copy.intro) + '</span></button>';
    }).join("");

    const role = state.selectedExploreRole;
    const copy = ROLE_COPY[role];
    detail.innerHTML = '<h3>' + t("roleExploreHeading", { role: t(copy.name) }) + '</h3>' +
      '<p>' + t(copy.intro) + '</p><ul>' + copy.features.map(function (feature) {
        return '<li>' + t(feature) + '</li>';
      }).join("") + '</ul><p class="demo-simulation-callout">' + t("roleExplorePrompt") + '</p>' +
      renderExploreActivity(role);
  }

  function renderExploreActivity(role) {
    const completed = state.exploreResults[role] === true;
    let extra = "";
    if (role === "professional") {
      extra = '<p><strong>' + t("selectedTooth") + ':</strong> FDI ' +
        state.exploreSelectedTooth + '</p><button class="demo-button demo-button-secondary" type="button" ' +
        'data-action="select-explore-tooth">' + t("roleProfessionalAction") +
        (state.exploreSelectedTooth === 36 ? "" : " — FDI 36") + '</button>';
    }
    const label = t(copyActionKey(role));
    return extra + '<div class="demo-inline-actions"><button class="demo-button demo-button-primary" type="button" ' +
      'data-action="explore-activity" data-role="' + role + '">' + label + '</button></div>' +
      (completed ? '<p class="demo-result" data-state="success">' + roleResult(role) + '</p>' : "");
  }

  function copyActionKey(role) {
    return ROLE_COPY[role].action;
  }

  function roleResult(role) {
    if (role === "patient") return t("roleResultPatient");
    if (role === "reception") {
      return t(state.exploreResults.reception === true ? "roleResultReceptionConflict" : "roleResultReceptionAvailable");
    }
    if (role === "assistant") return t("roleResultAssistant");
    if (role === "professional") return t("roleResultProfessional", { tooth: state.exploreSelectedTooth });
    const attendance = state.consultationFinished ? 1 : 0;
    return t(attendance === 1 ? "roleResultAdminSingular" : "roleResultAdminPlural", {
      attendance: String(attendance),
      balance: formatCurrency(450000 - state.paymentAmount)
    });
  }

  function showResult(message, isError) {
    const result = root.querySelector("#demo-widget [data-demo-result]");
    if (!result) {
      announce(message);
      return;
    }
    result.hidden = false;
    result.dataset.state = isError ? "error" : "success";
    result.textContent = message;
  }

  function updateField(target) {
    const field = target.getAttribute("data-field");
    if (field === "service" && VALID_SERVICES.indexOf(target.value) >= 0) state.service = target.value;
    if (field === "date") state.date = target.value;
    if (field === "reason") state.reason = target.value.slice(0, 120);
    if (field === "time" && APPOINTMENT_TIMES.indexOf(target.value) >= 0) {
      state.selectedTime = target.value;
      state.availabilityChecked = false;
      state.conflictShown = state.conflictShown || false;
    }
    if (field === "clinical-note") state.clinicalNote = target.value.slice(0, 280);
    if (field === "condition" && ["Caries", "Desgaste", "Restauración"].indexOf(target.value) >= 0) state.condition = target.value;
    if (field === "treatment" && ["Endodoncia", "Control", "Valoración"].indexOf(target.value) >= 0) state.treatment = target.value;
    if (field === "chat-role" && Object.prototype.hasOwnProperty.call(SUPPORT_ROLES, target.value)) state.chatRole = target.value;
    persistState();
  }

  function handleRequest() {
    const dateInput = root.querySelector('[data-field="date"]');
    const serviceInput = root.querySelector('[data-field="service"]');
    const reasonInput = root.querySelector('[data-field="reason"]');
    const today = localIsoDate(new Date());
    if (!dateInput || dateInput.value < today) {
      showResult(t("dateInvalid"), true);
      return;
    }
    if (!serviceInput || VALID_SERVICES.indexOf(serviceInput.value) < 0 ||
      !reasonInput || !reasonInput.value.trim()) {
      showResult(t("requiredRequest"), true);
      return;
    }
    state.date = dateInput.value;
    state.service = serviceInput.value;
    state.reason = reasonInput.value.trim().slice(0, 120);
    state.requestSubmitted = true;
    persistState();
    renderGuided();
    announce(t("requestDone"));
  }

  function checkSlot() {
    const timeInput = root.querySelector('[data-field="time"]');
    if (!timeInput) return;
    state.selectedTime = timeInput.value;
    if (state.selectedTime === "09:00") {
      state.conflictShown = true;
      state.availabilityChecked = false;
      persistState();
      renderGuided();
      announce(t("conflictMessage"));
      return;
    }
    state.availabilityChecked = true;
    persistState();
    renderGuided();
    announce(t("availableMessage"));
  }

  function confirmAppointment() {
    if (!state.conflictShown || !state.availabilityChecked || state.selectedTime === "09:00") {
      announce(t("needsConflict"));
      return;
    }
    state.appointmentConfirmed = true;
    persistState();
    renderGuided();
    announce(t("appointmentDone", {
      date: formatDate(state.date),
      time: state.selectedTime
    }));
  }

  function confirmPreparation() {
    const checked = Array.from(root.querySelectorAll('[data-field="prep-item"]:checked'));
    if (checked.length !== 3) {
      showResult(t("prepIncomplete"), true);
      return;
    }
    state.roomReady = true;
    persistState();
    renderGuided();
    announce(t("prepDone"));
  }

  function saveClinical() {
    const note = root.querySelector('[data-field="clinical-note"]');
    const condition = root.querySelector('[data-field="condition"]');
    const treatment = root.querySelector('[data-field="treatment"]');
    if (!note || !note.value.trim()) {
      showResult(t("clinicalRequired"), true);
      return;
    }
    state.clinicalNote = note.value.trim().slice(0, 280);
    state.condition = condition.value;
    state.treatment = treatment.value;
    state.clinicalNoteRecorded = true;
    state.toothMarked = true;
    state.treatmentRecorded = true;
    persistState();
    renderGuided();
    announce(t("clinicalSaved", { tooth: state.selectedTooth }));
  }

  function finishConsultation() {
    if (!state.clinicalNoteRecorded || !state.toothMarked || !state.treatmentRecorded) return;
    state.consultationFinished = true;
    persistState();
    renderGuided();
    announce(t("consultationDone"));
  }

  function updateCurrentStep() {
    const step = state.currentStep;
    const canAdvance = isStepComplete(state, step);
    if (!canAdvance || step >= STEPS.length - 1) return;
    state.currentStep += 1;
    persistState();
    renderGuided();
    document.getElementById("demo-step-title").focus();
  }

  function resetDemo() {
    removeStoredState();
    state = createInitialState();
    mode = "guided";
    render();
    announce(t("stateReset"));
    document.getElementById("demo-title").focus();
  }

  function askQuestion(questionId) {
    const question = SUPPORT_QUESTIONS.find(function (entry) { return entry[0] === questionId; });
    if (!question) return;
    state.chatHistory.push({ question: questionId, role: state.chatRole });
    state.chatHistory = state.chatHistory.slice(-8);
    state.chatAnswered = true;
    persistState();
    renderGuided();
    announce(t(question[2]));
  }

  function createTicket() {
    if (state.ticketCreated) return;
    state.ticketCreated = true;
    persistState();
    renderGuided();
    announce(t("ticketCreated"));
  }

  function chooseRole(role) {
    if (!Object.prototype.hasOwnProperty.call(ROLE_COPY, role)) return;
    state.selectedExploreRole = role;
    persistState();
    renderExplorer();
  }

  function doExploreActivity(role) {
    if (!Object.prototype.hasOwnProperty.call(ROLE_COPY, role)) return;
    state.exploreResults[role] = true;
    persistState();
    renderExplorer();
    announce(roleResult(role));
  }

  function handleAction(action, button) {
    if (action === "start-guided" || action === "show-guided") {
      setMode("guided");
      document.getElementById("guided-panel").scrollIntoView({
        behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth",
        block: "start"
      });
      document.getElementById("demo-step-title").focus();
      return;
    }
    if (action === "show-explorer") {
      setMode("explore");
      document.getElementById("role-explorer").scrollIntoView({
        behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth",
        block: "start"
      });
      document.getElementById("roles-title").focus();
      return;
    }
    if (action === "restart") {
      resetDemo();
      return;
    }
    if (action === "previous") {
      if (state.currentStep > 0) {
        state.currentStep -= 1;
        persistState();
        renderGuided();
        document.getElementById("demo-step-title").focus();
      }
      return;
    }
    if (action === "next") {
      updateCurrentStep();
      return;
    }
    if (action === "submit-request") {
      handleRequest();
      return;
    }
    if (action === "check-slot") {
      checkSlot();
      return;
    }
    if (action === "confirm-appointment") {
      confirmAppointment();
      return;
    }
    if (action === "confirm-prep") {
      confirmPreparation();
      return;
    }
    if (action === "select-tooth") {
      const tooth = Number(button.getAttribute("data-tooth"));
      if (FDI_TEETH.some(function (quadrant) { return quadrant.teeth.indexOf(tooth) >= 0; })) {
        state.selectedTooth = tooth;
        persistState();
        renderGuided();
      }
      return;
    }
    if (action === "save-clinical") {
      saveClinical();
      return;
    }
    if (action === "finish-consultation") {
      finishConsultation();
      return;
    }
    if (action === "add-payment") {
      state.paymentAmount = 150000;
      persistState();
      renderGuided();
      announce(t("paymentAdded", { amount: formatCurrency(150000) }));
      return;
    }
    if (action === "finish-payment") {
      state.paymentAmount = 450000;
      persistState();
      renderGuided();
      announce(t("paymentAdded", { amount: formatCurrency(300000) }));
      return;
    }
    if (action === "view-report") {
      state.reportViewed = true;
      persistState();
      renderGuided();
      announce(t("reportDone"));
      return;
    }
    if (action === "ask-question") {
      askQuestion(button.getAttribute("data-question"));
      return;
    }
    if (action === "create-ticket") {
      createTicket();
      return;
    }
    if (action === "ticket-status") {
      announce(state.ticketCreated ? t("ticketReceived") : t("ticketPending"));
      return;
    }
    if (action === "choose-role") {
      chooseRole(button.getAttribute("data-role"));
      return;
    }
    if (action === "explore-activity") {
      doExploreActivity(button.getAttribute("data-role"));
      return;
    }
    if (action === "select-explore-tooth") {
      state.exploreSelectedTooth = state.exploreSelectedTooth === 36 ? 16 : 36;
      persistState();
      renderExplorer();
    }
  }

  root.addEventListener("click", function (event) {
    const button = event.target.closest("[data-action]");
    if (!button || button.disabled) return;
    handleAction(button.getAttribute("data-action"), button);
  });

  root.addEventListener("input", function (event) {
    const target = event.target;
    if (target.matches("[data-field]")) updateField(target);
  });

  root.addEventListener("change", function (event) {
    const target = event.target;
    if (target.matches("[data-field]") && target.type !== "checkbox") {
      updateField(target);
      if (target.getAttribute("data-field") === "time") renderGuided();
    }
  });

  document.addEventListener("i18n:change", function () {
    render();
  });

  state = restoreState();
  render();
})();
