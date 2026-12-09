# Brief do novo site — direção "Registro"

Data: 09/12/2026 · substitui a escolha entre A–I como estrutura

## 1. A ideia em uma frase

O site é o **registro de manutenção do app**: entradas numeradas e datadas, quadro de estado das
fontes, fichas de versão, selos de verificação e notas de margem. Não é uma landing que descreve
o produto — é o documento que acompanha o produto.

## 2. Por que não é A–I

- **A (janela do app)** imita a interface: vira cenário e envelhece a cada mudança de tela.
- **B (mangá)** e **G (biblioteca)** são metáforas decorativas: bonitas, frágeis e difíceis de manter.
- **C (editorial)**, **E (ficha)** e **H (release)** são só formatos de documento, sem espinha própria.
- **D (terminal)** e **I (scroll-story)** trocam layout por efeito.
- **Registro** usa a única coisa que nenhum outro leitor de mangá tem: **o histórico de testes e
  versões**. O visitante entende o que é o app lendo o que foi verificado, quando e com qual
  resultado — e o dado não é enfeite, é o conteúdo.

## 3. Princípios

1. **Estrutura antes de ornamento.** Cada bloco tem função declarada (entrada, quadro, ficha,
   selo). Se um bloco não tem função, ele não existe.
2. **Dado é conteúdo.** Versão, tamanho, hash, estado de fonte, data de teste aparecem como dado,
   não como adjetivo. Nada de "rápido" onde cabe "abre em 0,8 s".
3. **Uma assimetria por dobra.** Coluna de margem com notas, entrada deslocada, figura sangrada —
   uma quebra por tela, nunca três competindo.
4. **Tipografia faz o trabalho.** Contraste de escala, não de efeito: sem gradiente, sem brilho,
   sem sombra difusa, sem pill.
5. **Teste do outro app.** Se o layout serviria para um app de finanças trocando o texto, está
   genérico. O critério de aceite é: nenhum bloco pode ser reaproveitado sem virar mentira.

## 4. Esqueleto da página

Cabeçalho fixo de 56 px: marca à esquerda, índice das entradas no centro (001–007), botão de
download à direita. Uma régua de 1 px fecha o cabeçalho.

**Capa (sem entrada).** Largura total, 72vh no máximo.
- Nome à esquerda em 64–72 px, versão e data em monoespaçado abaixo.
- Uma frase de 12 palavras: o que é, para quem, em que plataforma.
- Faixa de dados em uma linha: `v2.11.0 · 83,9 MB · Windows 10/11 · Android 7.0+ · MIT`.
- Botões: um primário (Windows), um secundário (Android), ambos à esquerda.
- À direita, uma única figura: a home do app, sem moldura de janela, sem bolinhas, sem badge.
- Fundo: o papel de parede `marinho-theme.jpg` apenas nesta faixa, com véu de 0,86.

**001 — Fontes (quadro de estado).** A seção mais importante da página.
- Tabela de 14 linhas, colunas: `#`, Fonte, Tipo (livre/+18), Acesso (público/login opcional),
  Estado (ok / sem páginas / bloqueada por DNS), Última verificação.
- As seis linhas +18 ficam **ocultas** até o switch "mostrar +18" ligar, igual ao app. O contador
  "8 de 14 visíveis" diz que existem. Esmaecer o texto derrubava o contraste para 2,3:1 e reprovava
  em AA; ocultar é fiel ao produto e legível.
- Nota de margem explicando o Suki e o DNS filtrado, com data.
- Nada de chip: chip é ornamento, tabela é informação.

**002 — Universos.** Diagrama em HTML/SVG.
- Uma obra central, as 8 relações ao redor, 4 abas de ordem; clicar reordena a lista.
- Nota de margem: "nada é copiado; capítulos, lidos e favoritos continuam únicos".
- Uma figura: a página de universo do app, com chamadas 1–4 apontando para banner, ★, relações e abas.

**003 — Leitor.** Uma figura sangrada, de ponta a ponta do container.
- Captura real com controles que funcionam: largura (slider), rolagem contínua/página (toggle).
- Legenda com measure de leitura e atalhos principais em keycaps.
- Nota de margem sobre o decodificador de imagens e o cache.

**004 — Instalação.** Entrada em duas colunas (Windows | Android), passos numerados.
- Windows: baixar, executar, SmartScreen (selo "sem certificado comercial — SHA-256 abaixo"),
  primeira fonte.
- Android: baixar APK, permitir instalação, instalar por cima (selo "dados preservados"),
  atualização interna.
- Cada passo com o resultado esperado, não com promessa.

**005 — Atualizações.** Duas partes.
- Ficha de artefatos: tabela com plataforma, arquivo, tamanho, sha256 (monoespaçado, botão copiar).
- Registro de versões: lista de releases com versão, data e três bullets cada, vinda de
  `docs/releases/*.md`.

**006 — Perguntas.** Lista numerada com pergunta à esquerda e resposta em coluna de 60ch.
- Sem acordeão: o texto é curto e a lista aberta lê melhor; acordeão é padrão de template.

**Rodapé / colofão.** Letra miúda de verdade: tecnologias, licença, créditos do papel de parede,
data da última verificação, aviso de que o site não hospeda mangás.

## 5. Sistema visual

**Cores (papéis, não nomes).**
`fundo #08101d` · `papel #111d33` · `papel-2 #172540` · `régua #2a3d5f` · `texto #ecf2fc` ·
`apagado #93a6c4` · `acento #2f6bd9` (só controle e link) · `acento-claro #7fb2ff` (hover) ·
`âmbar #e89b4a` (só selo de atenção) · `verde #5ad6a6` (só estado ok).

**Tipografia.**
- Display: `Segoe UI Variable Display`, 600, tracking −0,02em. Tamanhos: 68 / 40 / 26.
- Texto: `Segoe UI`, 400, 17 px / 1,65, medida 62–68ch.
- Dado: `Cascadia Mono`, 400, 13 px, tabular, cor apagada quando é rótulo.
- Rótulo de seção: 11 px, caixa alta, tracking 0,18em, apagado.
- Escala completa: 11 · 13 · 15 · 17 · 21 · 26 · 40 · 68. Nada fora dela.

**Grade.** 12 colunas, gutter 24, container 1120. Conteúdo ocupa 8, margem 3, respiro 1.
Entradas ímpares alinhadas à coluna 1; pares deslocadas uma coluna, para o olho não deslizar.

**Espaço.** Múltiplos de 4. Entre entradas 96 px; entre título e corpo 16; entre linhas de tabela 12.

**Bordas e raio.** Régua de 1 px em vez de sombra. Raio 4 px em campos e botões, 0 em tabelas e
painéis. Proibido: raio 18, sombra difusa, gradiente radial, glow.

**Ícones.** Só onde o app usa: download, copiar, seta de link. Nunca um ícone por card.

**Movimento.** 120 ms em hover e foco; uma única revelação por entrada (opacidade 0→1, 8 px),
sem escalonamento. `prefers-reduced-motion` desliga tudo.

## 6. Componentes

1. **Cabeçalho de entrada:** número `001`, título, data, régua de 1 px, nota de margem opcional.
2. **Quadro de estado:** tabela com cabeçalho em caixa alta 11 px, linhas de 44 px, estado como
   texto + ponto de cor (nunca badge).
3. **Selo:** retângulo de 1 px, texto 11 px caixa alta, levemente inclinado (−1,5°), no máximo
   dois por página.
4. **Figura com chamadas:** número em círculo de 1 px sobre a captura, legenda com a lista.
5. **Ficha:** par rótulo/valor em duas colunas, valor em monoespaçado.
6. **Barra de download:** fixa no topo à direita; em telas pequenas vira barra inferior de 56 px.
7. **Nota de margem:** 13 px, apagado, com régua à esquerda de 2 px.

## 7. Regras de copy

- Proibido: "de verdade", "feito para", "sem esperar", "rápido", "poderoso", "tudo em um só lugar".
- Cada afirmação vem com número, data ou nome de arquivo.
- Assumir limites: Suki sem páginas, DNS que bloqueia, SmartScreen, sem certificado pago.
- Voz ativa, frase curta, zero exclamação.
- Título de seção é rótulo ("Fontes"), não manchete ("Conheça as fontes incríveis").

## 8. Responsivo

- **≥1080:** grade de 12 colunas, margem com notas, cabeçalho completo.
- **900–1079:** margem vira nota abaixo do bloco; figuras mantêm proporção; tabela de fontes
  esconde as colunas "acesso" e "verificação".
- **<900:** uma coluna, cabeçalho com índice em gaveta, barra de download inferior; tabela de
  fontes vira lista de duas linhas por fonte; keycaps quebram em linha.
- **360 px:** nada de rolagem horizontal; figuras com 100% de largura; medida de texto 46ch.

## 9. O que sai do site atual

- Pill de versão no herói, badge flutuante "3 temas", moldura com três bolinhas.
- Os 7 cards com ícone e o selo "novo na 2.11".
- O ritmo repetido `kicker → h2 → lead` em todas as seções.
- As 3 estatísticas decorativas (4/8/0) como blocos grandes.
- Gradiente radial de fundo em cada seção, sombra difusa, raio 18.
- Acordeão de FAQ, chips de fonte, botões fantasmas repetidos.
- Copy de marketing listada na seção 7.

## 10. Conteúdo a levantar antes de desenhar

| Dado | Onde está |
|---|---|
| Chave, nome, +18, login e estado de cada uma das 14 fontes | `android/.../sources/` e `src/SoloMangas/Sources/` |
| Lista real de atalhos de teclado | `MainWindow.cs` / `ReaderPage.cs` |
| Campos e formato do `store.json` | `LocalStore.cs` |
| Changelog das versões 2.8 → 2.11 | `docs/releases/*.md` |
| Tempos e limites reais do leitor (cache, paralelismo) | `ImageLoader.cs`, `ReaderPage.cs` |
| Peso/tamanho por plataforma e hashes | `update.json`, `update-android.json` |

## 11. Fases e critérios de aceite

**Fase 0 — Levantamento (sem código de site).** Tabela de fontes preenchida, atalhos listados,
changelog extraído, campos do store. Aceite: nenhum dado inventado, cada linha com origem no código.

**Fase 1 — Esqueleto.** Tokens, grade, cabeçalho, capa, rodapé, navegação por âncora.
Aceite: 3 larguras (1440, 900, 360) sem rolagem horizontal, contraste AA, teclado funcionando.

**Fase 2 — Entradas 001 e 005.** Quadro de fontes e registro de versões, com dados da fase 0.
Aceite: 14 linhas corretas, filtro +18, sha copiável, changelog com 4 versões.

**Fase 3 — Entradas 002, 003 e 004.** Universos, leitor e instalação.
Aceite: abas de ordem mudam a lista, controles do leitor funcionam, passos com resultado esperado.

**Fase 4 — Acabamento.** Selos, notas de margem, figuras com chamadas, movimento.
Aceite: no máximo 2 selos, 1 revelação por entrada, nada animando em `reduced-motion`.

**Fase 5 — Prova.** Comparação lado a lado com as capturas do app, auditoria de contraste,
teste do outro app, publicação em Pages e Cloudflare.

## 12. Riscos

- **Frieza.** O registro pode parecer documentação. Mitigação: capa com o papel de parede, uma
  figura grande por entrada e copy humana (sem adjetivo, mas com voz).
- **Dado falso.** Estado de fonte envelhece. Mitigação: a tabela carrega a data da verificação e a
  página diz como cada estado foi medido.
- **Peso do desenho.** Figuras com chamadas exigem precisão. Mitigação: chamadas em CSS sobre a
  imagem, sem editar PNG.
- **Escopo.** Se a fase 0 atrasar, a fase 2 não começa. Mitigação: fases independentes, cada uma
  publicável.

## 13. Teste final anti-IA

Responder "não" a todas:

1. A primeira dobra tem pill, dois botões e um screenshot em moldura?
2. Alguma seção é uma grade de cards iguais com ícone?
3. Existe uma estatística grande sem fonte ou data?
4. Algum texto poderia estar em qualquer app trocando o substantivo?
5. Há gradiente, glow ou sombra difusa decorando?
6. O FAQ é um acordeão de nove perguntas genéricas?
7. A página teria a mesma cara sem as capturas do app?
8. Alguma informação está ali só para preencher espaço?
