// Inyecta el footer dinámicamente solo si no fue incluido en el HTML del layout
document.addEventListener('DOMContentLoaded', () => {
    if (document.getElementById('dynamic-footer')) return;

    const footerHTML = `
    <footer id="dynamic-footer" class="site-footer" role="contentinfo">
      <p data-i18n="footer.copyright">© 2025 SmileTrack. Todos los derechos reservados.</p>
      <p class="footer-sub" data-i18n="footer_project">Proyecto Formativo ADSO — SENA</p>
    </footer>
  `;

    document.body.insertAdjacentHTML('beforeend', footerHTML);
    window.I18N?.apply(document.getElementById('dynamic-footer'));

    const clearAuthStorage = () => {
      try {
        localStorage.removeItem('token');
        localStorage.removeItem('authToken');
        localStorage.removeItem('accessToken');
        localStorage.removeItem('refreshToken');
        sessionStorage.removeItem('token');
        sessionStorage.removeItem('authToken');
        sessionStorage.removeItem('accessToken');
        sessionStorage.removeItem('refreshToken');
      } catch (error) {
        console.warn('No se pudo limpiar el almacenamiento local de autenticación.', error);
      }
    };

    document.querySelectorAll('form.nav-logout-form').forEach((form) => {
      form.addEventListener('submit', clearAuthStorage);
    });
});