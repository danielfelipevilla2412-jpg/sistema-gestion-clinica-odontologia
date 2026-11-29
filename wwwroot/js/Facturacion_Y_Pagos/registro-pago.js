(() => {
  const form = document.getElementById('registroPago');
  if (!form) return;

  const { Metodo: metodo, Monto: monto, Recibido: recibido } = form.elements;
  const saldo = Math.round(Number(form.dataset.saldo) * 100);
  const formato = new Intl.NumberFormat('es-CO', { style: 'currency', currency: 'COP' });
  const cambio = document.getElementById('cambioPago');

  function actualizar() {
    const online = metodo.value === '3' && form.elements.canal?.value === 'online';
    form.querySelector('button[type=submit]').textContent = online ? 'Continuar a la pasarela' : 'Guardar operación';
    form.querySelectorAll('[data-metodos]').forEach(grupo => {
      const activo = grupo.dataset.metodos.split(' ').includes(metodo.value) && !(online && grupo.hasAttribute('data-datafono'));
      grupo.hidden = !activo;
      grupo.disabled = !activo;
    });
    const abono = Math.round(monto.valueAsNumber * 100);
    const entregado = Math.round(recibido.valueAsNumber * 100);
    monto.setCustomValidity(abono > saldo ? 'El abono supera el saldo pendiente.' : '');
    const insuficiente = metodo.value === '1' && Number.isFinite(entregado) && entregado < abono;
    recibido.setCustomValidity(insuficiente ? 'El efectivo recibido debe cubrir el abono.' : '');
    cambio.textContent = metodo.value === '1' && Number.isFinite(abono) && entregado >= abono
      ? 'Cambio: ' + formato.format((entregado - abono) / 100)
      : '';
  }

  form.addEventListener('input', actualizar);
  form.addEventListener('change', actualizar);
  actualizar();
})();
