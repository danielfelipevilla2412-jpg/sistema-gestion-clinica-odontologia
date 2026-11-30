(() => {
  const estados = {
    caries: 'Caries',
    endodoncia: 'Endodoncia',
    sellante: 'Sellante',
    placa: 'Placa',
    sano: 'Sano',
    obturacion: 'Obturación',
    restauracion: 'Restauración',
    corona: 'Corona',
    extraccion: 'Extracción',
    ausente: 'Ausente',
    implante: 'Implante',
    fractura: 'Fractura',
    protesis: 'Prótesis'
  };
  const arcadas = [
    {
      nombre: 'superior',
      filas: [
        { denticion: 'permanente', cuadrantes: [['18', '17', '16', '15', '14', '13', '12', '11'], ['21', '22', '23', '24', '25', '26', '27', '28']] },
        { denticion: 'temporal', cuadrantes: [['55', '54', '53', '52', '51'], ['61', '62', '63', '64', '65']] }
      ]
    },
    {
      nombre: 'inferior',
      filas: [
        { denticion: 'temporal', cuadrantes: [['85', '84', '83', '82', '81'], ['71', '72', '73', '74', '75']] },
        { denticion: 'permanente', cuadrantes: [['48', '47', '46', '45', '44', '43', '42', '41'], ['31', '32', '33', '34', '35', '36', '37', '38']] }
      ]
    }
  ];

  const render = (container, tratamientos, onSelect, onFocus, seleccionado) => {
    if (!container) return;
    container.replaceChildren();

    arcadas.forEach(arcada => {
      const section = document.createElement('section');
      section.className = 'fdi-arch-section';
      const heading = document.createElement('h3');
      heading.className = 'fdi-arch-title';
      heading.textContent = `Arcada ${arcada.nombre.toLowerCase()}`;
      arcada.filas.forEach(fila => {
        const row = document.createElement('div');
        row.className = `fdi-arch-row fdi-arch-row--${fila.denticion}`;

        const rowLabel = document.createElement('span');
        rowLabel.className = 'fdi-row-label';
        rowLabel.textContent = fila.denticion;
        row.appendChild(rowLabel);

        const arch = document.createElement('div');
        arch.className = 'fdi-arch';

        fila.cuadrantes.forEach((cuadrante, index) => {
          const group = document.createElement('div');
          group.className = 'fdi-quadrant';
          group.dataset.count = String(cuadrante.length);
          group.setAttribute(
            'aria-label',
            `Cuadrante ${cuadrante[0][0]} (${index === 0 ? 'derecho' : 'izquierdo'} del paciente), dentición ${fila.denticion}, arcada ${arcada.nombre}`
          );

          cuadrante.forEach(numero => {
            const button = document.createElement('button');
            const estado = tratamientos[numero] || '';
            button.type = 'button';
            button.className = 'fdi-tooth';
            if (fila.denticion === 'temporal') button.classList.add('fdi-tooth--temporal');
            if (estado in estados) button.classList.add(`fdi-tooth--${estado}`);
            if (String(seleccionado || '') === numero) button.classList.add('fdi-tooth--selected');
            button.textContent = numero;
            button.dataset.numeroFdi = numero;
            button.dataset.denticion = fila.denticion;
            button.title = `Diente ${numero}${estado in estados ? `: ${estados[estado]}` : ': sin estado registrado'}`;
            button.setAttribute('aria-label', `${button.title}, dentición ${fila.denticion}`);
            button.setAttribute('aria-pressed', String(String(seleccionado || '') === numero));
            button.addEventListener('click', () => onSelect?.(numero));
            button.addEventListener('mouseenter', () => onFocus?.(numero, button));
            button.addEventListener('focus', () => onFocus?.(numero, button));
            button.addEventListener('mouseleave', () => onFocus?.(null, button));
            button.addEventListener('blur', () => onFocus?.(null, button));
            group.appendChild(button);
          });

          arch.appendChild(group);
        });

        arch.addEventListener('mouseleave', () => onFocus?.(null));
        row.appendChild(arch);
        section.appendChild(row);
      });

      section.prepend(heading);
      container.appendChild(section);
    });
  };

  window.SmileTrackOdontogramaFDI = { render, estados, arcadas };
})();
