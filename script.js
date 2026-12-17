/* ============================================================ registro ===
   Comportamento da página: índice móvel, entrada ativa, filtro +18,
   largura de leitura, cópia de hash, lightbox e revelação única.
   Nada aqui depende de biblioteca.
   ========================================================================= */

(() => {
  'use strict';

  const $ = (sel, ctx = document) => ctx.querySelector(sel);
  const $$ = (sel, ctx = document) => Array.from(ctx.querySelectorAll(sel));

  /* ------------------------------------------------------- capacidade -- */

  /* Trilha 1: animação presa à rolagem. O CSS inteiro dessa trilha mora
     dentro de @supports e só vale com esta classe no <html>. Sem ela, nada
     é escondido e a página fica estática, que é o fallback correto. */
  const suportaRolagem =
    typeof CSS !== 'undefined' &&
    CSS.supports &&
    CSS.supports('animation-timeline: scroll()') &&
    CSS.supports('animation-timeline: view()');

  if (suportaRolagem) document.documentElement.classList.add('movimento-css');

  /* ------------------------------------------------------------ índice -- */

  const indice = $('#indice');
  const indiceBotao = $('.indice-botao');

  const fecharIndice = () => {
    if (!indice || !indiceBotao) return;
    indice.classList.remove('aberto');
    indiceBotao.setAttribute('aria-expanded', 'false');
  };

  if (indice && indiceBotao) {
    indiceBotao.addEventListener('click', () => {
      const aberto = indice.classList.toggle('aberto');
      indiceBotao.setAttribute('aria-expanded', String(aberto));
    });

    indice.addEventListener('click', (event) => {
      if (event.target.closest('a')) fecharIndice();
    });

    document.addEventListener('keydown', (event) => {
      if (event.key === 'Escape' && indice.classList.contains('aberto')) {
        fecharIndice();
        indiceBotao.focus();
      }
    });

    document.addEventListener('click', (event) => {
      if (!indice.classList.contains('aberto')) return;
      if (event.target.closest('#indice') || event.target.closest('.indice-botao')) return;
      fecharIndice();
    });

    window.addEventListener('resize', () => {
      if (window.innerWidth > 900) fecharIndice();
    });
  }

  /* --------------------------------------------------------- entrada ativa -- */

  const links = $$('.indice a[href^="#"]');
  const alvos = links
    .map((link) => ({ link, secao: $(link.getAttribute('href')) }))
    .filter((item) => item.secao);

  if ('IntersectionObserver' in window && alvos.length) {
    const visiveis = new Set();

    const observer = new IntersectionObserver((entradas) => {
      entradas.forEach((entrada) => {
        if (entrada.isIntersecting) visiveis.add(entrada.target.id);
        else visiveis.delete(entrada.target.id);
      });

      let ativo = null;
      for (const item of alvos) {
        if (visiveis.has(item.secao.id)) { ativo = item; break; }
      }

      links.forEach((link) => link.classList.remove('ativo'));
      if (ativo) ativo.link.classList.add('ativo');
    }, { rootMargin: '-45% 0px -45% 0px', threshold: 0 });

    alvos.forEach((item) => observer.observe(item.secao));
  }

  /* ---------------------------------------------------------- filtro +18 -- */

  const filtro = $('#filtro-18');
  const contador = $('#contador-visiveis');
  const contadorCaixa = contador ? contador.closest('.contador') : null;
  const linhasAdultas = $$('.linha-18');

  const atualizarContador = () => {
    if (!contador) return;
    const total = linhasAdultas.length + ($$('#corpo-fontes tr').length - linhasAdultas.length);
    const ligado = filtro ? filtro.checked : false;
    const visiveis = ligado ? total : total - linhasAdultas.length;
    contador.textContent = String(visiveis);
  };

  if (filtro) {
    filtro.addEventListener('change', () => {
      document.body.classList.toggle('mostrar-18', filtro.checked);
      atualizarContador();

      /* O número muda de 8 para 14 sem nenhum outro sinal. Um pulso de
         220 ms diz onde olhar. */
      if (contadorCaixa) {
        contadorCaixa.classList.remove('contou');
        void contadorCaixa.offsetWidth;
        contadorCaixa.classList.add('contou');
      }
    });
    atualizarContador();
  }

  /* ------------------------------------------------- largura de leitura -- */

  const largura = $('#largura');
  const larguraSaida = $('#largura-saida');
  const moldura = $('#leitor-moldura');

  if (largura && moldura) {
    const aplicar = () => {
      const valor = Number(largura.value);
      moldura.style.setProperty('--largura-leitura', `${valor}%`);
      if (larguraSaida) larguraSaida.textContent = `${valor}%`;
    };
    largura.addEventListener('input', aplicar);
    aplicar();
  }

  /* ---------------------------------------------------------- lightbox -- */

  const lightbox = $('#lightbox');
  const lightboxImg = $('#lightbox-img');
  const lightboxTitulo = $('#lightbox-titulo');
  const lightboxLegenda = $('#lightbox-legenda');
  const lightboxFechar = lightbox ? $('.lightbox-fechar', lightbox) : null;
  let ultimoGatilho = null;

  const abrir = (gatilho) => {
    if (!lightbox || !lightboxImg) return;
    ultimoGatilho = gatilho;

    lightboxImg.src = gatilho.dataset.full || '';
    lightboxImg.alt = $('img', gatilho)?.alt || '';
    if (lightboxTitulo) lightboxTitulo.textContent = gatilho.dataset.titulo || '';
    if (lightboxLegenda) lightboxLegenda.textContent = gatilho.dataset.legenda || '';

    lightbox.classList.add('open');
    lightbox.setAttribute('aria-hidden', 'false');
    document.body.style.overflow = 'hidden';
    lightboxFechar?.focus();
  };

  const fechar = () => {
    if (!lightbox || !lightbox.classList.contains('open')) return;
    lightbox.classList.remove('open');
    lightbox.setAttribute('aria-hidden', 'true');
    document.body.style.overflow = '';
    lightboxImg.src = '';
    ultimoGatilho?.focus();
    ultimoGatilho = null;
  };

  if (lightbox) {
    $$('[data-shot]').forEach((gatilho) => {
      gatilho.addEventListener('click', () => abrir(gatilho));
    });

    lightboxFechar?.addEventListener('click', fechar);

    lightbox.addEventListener('click', (event) => {
      if (event.target === lightbox) fechar();
    });

    document.addEventListener('keydown', (event) => {
      if (!lightbox.classList.contains('open')) return;
      if (event.key === 'Escape') { fechar(); return; }
      if (event.key === 'Tab') {
        event.preventDefault();
        lightboxFechar?.focus();
      }
    });
  }

  /* ------------------------------------------------------------ copiar -- */

  const copiar = async (texto) => {
    if (navigator.clipboard && window.isSecureContext) {
      await navigator.clipboard.writeText(texto);
      return;
    }
    const area = document.createElement('textarea');
    area.value = texto;
    area.setAttribute('readonly', '');
    area.style.position = 'fixed';
    area.style.opacity = '0';
    document.body.appendChild(area);
    area.select();
    document.execCommand('copy');
    document.body.removeChild(area);
  };

  $$('[data-copy]').forEach((botao) => {
    botao.addEventListener('click', async () => {
      const original = botao.textContent;
      try {
        await copiar(botao.dataset.copy || '');
        botao.textContent = 'copiado';
        botao.classList.add('copiado');
      } catch {
        botao.textContent = 'falhou';
      }
      window.setTimeout(() => {
        botao.textContent = original;
        botao.classList.remove('copiado');
      }, 2200);
    });
  });

  /* ------------------------------------------------------------ revelar -- */

  /* Trilha 2, só quando a trilha 1 não existe. Com `animation-timeline` o
     próprio CSS revela cada seção presa ao scroll; ligar as duas coisas
     esconderia a seção duas vezes. */
  const alvosReveal = $$('[data-reveal]');
  const reduzido = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  if (!suportaRolagem && alvosReveal.length && !reduzido) {
    document.body.classList.add('revelar');

    if ('IntersectionObserver' in window) {
      const observador = new IntersectionObserver((entradas) => {
        entradas.forEach((entrada) => {
          if (!entrada.isIntersecting) return;
          entrada.target.classList.add('visivel');
          observador.unobserve(entrada.target);
        });
      }, { rootMargin: '0px 0px -6% 0px', threshold: 0.04 });

      alvosReveal.forEach((alvo) => observador.observe(alvo));

      /* Rede de segurança: captura headless e motor antigo não deixam
         nenhuma entrada invisível. */
      window.setTimeout(() => {
        alvosReveal.forEach((alvo) => alvo.classList.add('visivel'));
      }, 1600);
    } else {
      alvosReveal.forEach((alvo) => alvo.classList.add('visivel'));
    }
  }
})();
