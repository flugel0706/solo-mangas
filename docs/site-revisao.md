# Site do Solo Mangás — estudo e replanejamento

Data: 09/12/2026 · versão analisada: Windows 2.11.0 / Android 1.2.0

## 1. Inventário do que existe hoje

Arquivos: `site/index.html` (510 linhas), `styles.css` (1.576 linhas), `script.js` (205 linhas),
`assets/` (logo, favicon, 7 capturas, `marinho-theme.jpg`, `cod-theme.jpg` sem uso).

Ordem das seções:

| # | Seção | Elementos | Linhas (html) |
|---|-------|-----------|---------------|
| 1 | Header fixo | logo, 6 links, CTA "Baixar 2.11.0" | 23–51 |
| 2 | Hero | pill de versão, h1 com `em`, lead, 2 botões, 3 metas, screenshot em moldura de janela, badge flutuante | 54–95 |
| 3 | Faixa de fontes | rótulo + 14 chips + nota do +18 | 97–118 |
| 4 | Recursos | 7 cards idênticos (ícone SVG, h3, p), um com selo "novo" | 120–190 |
| 5 | Novidades | artigo grande (6 bullets + 3 estatísticas) + timeline de 4 versões | 192–245 |
| 6 | Capturas | galeria 3×2 de screenshots com lightbox | 247–301 |
| 7 | Como usar | 3 passos iguais + nota de requisitos | 303–330 |
| 8 | Download | 2 cards de plataforma (meta-grid 4 itens + hash + 2 botões + nota) + card de atualização | 332–412 |
| 9 | FAQ | 9 `<details>` iguais | 414–466 |
| 10 | Rodapé | marca, 8 links, legal | 469–495 |

CSS em 15 blocos: layout, header, buttons, hero, sources, features, release, gallery, steps,
download, faq, footer, lightbox, reveal, responsive. Três breakpoints: 1080, 900, 640.
JS: menu mobile, scroll reveal (38 elementos `.reveal`), copiar hash, lightbox, âncoras.

## 2. Por que parece genérico

1. **O herói é o template padrão de landing de app.** Pill de versão → h1 com uma palavra em
   destaque → parágrafo → dois botões → lista de metadados → screenshot em moldura de janela com
   três bolinhas e um badge flutuante (`index.html` 54–95). Qualquer app de qualquer assunto ocupa
   exatamente esses mesmos slots. Nada ali é específico do Solo Mangás.

2. **Sete cards com o mesmo molde.** `.features` é uma grade 3×2 (`styles.css` 626) em que todo
   card tem ícone, h3 e parágrafo, mesmo padding, mesmo raio de 18 px. Um card não se distingue do
   outro por função, só por texto. O selo "novo na 2.11" é outro pill.

3. **Ritmo repetido sete vezes.** Toda seção abre com `kicker → h2 → lead` (`.section-head`),
   centralizado no mesmo eixo, com o mesmo espaçamento de 92 px e alternância plano/plano-alt.
   A página não tem aceleração nem quebra; é uma pilha uniforme.

4. **Copy de marketing, não de produto.** "Feito para ler, não para esperar", "Nativo de verdade",
   "Capas sem espera" — afirmações que qualquer app poderia assinar. Os fatos que só este produto
   tem ficam escondidos ou ausentes: quais das 14 fontes exigem login, qual está limitada (Suki sem
   páginas), quantos atalhos de teclado existem, como o `store.json` é gravado, quais relações de
   universo existem (8), quais ordens (4), qual o peso e a origem do executável.

5. **Nenhum artefato real do produto na página.** Não há tabela de fontes, tabela de versões,
   mapa de atalhos, árvore de dados, cronologia como dado, nem os manifestos do updater além de
   links soltos (`update.json`, 368). Tudo isso existe no app e é justamente o que daria
   especificidade à página.

6. **Sem prova interativa.** A seção "Capturas" é uma grade de 6 imagens estáticas (`257–299`).
   O leitor, que é o coração do app, aparece como screenshot e não como algo que a página sabe
   fazer. O lightbox abre a imagem maior; nada além disso.

7. **Hierarquia tipográfica fraca.** Um h1 grande e oito h2 no mesmo corpo e peso; sem escala
   intermediária, sem números, sem rótulos monoespaçados, sem contraste entre título, dado e
   prosa. A página inteira fala no mesmo tom.

8. **Paleta certa, superfície chapada.** O azul-marinho está correto, mas todo painel é a mesma
   superfície +1 tom sobre o fundo, com o mesmo raio e a mesma sombra difusa. Falta estrutura
   visível: réguas de 1 px, agrupamento por densidade, áreas com função declarada.

## 3. O que já está bom e deve sobreviver

- A paleta Azul marinho e o papel de parede (`marinho-theme.jpg`) — identidade já conquistada.
- Os fatos e números do download: versão, tamanho, pacote, hash, botão de copiar.
- O tom honesto das notas (SmartScreen, APK por cima, limite do Suki, DNS filtrado no FAQ).
- Os assets de captura reais, o lightbox, o `prefers-reduced-motion`, o skip-link.
- A ideia de mostrar o app como janela: hoje ela aparece só como moldura decorativa no herói.

## 4. Três direções possíveis

### A. "Janela do app" (recomendada)

O site deixa de ser uma landing e passa a ser uma instância do próprio app, em HTML.

- **Estrutura:** trilho fixo à esquerda (220 px) com as seções como itens de menu — Início,
  Catálogo, Universos, Leitor, Fontes, Atualizações, Download —, barra de título com o nome da
  versão e controles de janela desenhados, conteúdo à direita em painéis.
- **Herói = home do app:** destaque da fonte, faixa "Continuar lendo" e a fileira de fontes viram
  componentes de verdade na página, não screenshot. A captura real fica reservada ao leitor e ao
  catálogo.
- **Seção Fontes vira tabela:** 14 linhas com colunas Tipo (livre/+18), Acesso (público/login
  opcional), Estado (ok, sem páginas no Suki), Teste (o app tem botão por fonte).
- **Download vira painel de Configurações:** linha de metadados monoespaçada, hash, botões
  alinhados à direita, nota em régua.
- **Novidades vira lista de commits/changelog** com versão, data e três bullets por release.
- **Atalhos de teclado** como keycaps — conteúdo que só existe neste app.
- **CSS:** raio 8–10 px, réguas de 1 px, espaçamento em múltiplos de 4/8, monoespaçado só para
  dado. Zero card com ícone flutuante; ícones só onde o app usa.
- **Risco:** exige reescrever HTML e boa parte do CSS (1.576 linhas), mas preserva paleta, assets,
  JS de lightbox/hash e todo o conteúdo factual.

### B. "Página de mangá"

Painéis com calha preta, numeração de página, meio-tom, capítulos como seções, selos de leitura.
Mais autoral e memorável, porém mais difícil de ler em tela pequena e com risco de virar
novidade que cansa. Bom como camada de detalhe (borda de painel nas capturas), arriscado como
estrutura inteira.

### C. "Editorial técnico"

Tipografia grande, índice numerado, réguas, tabelas de versão e changelog, zero cards. Sóbrio e
denso, tipo revista de engenharia. Resolve o problema do genérico com pouco risco, mas aproveita
menos o produto: a página fica mais "documentação" do que "o app".

**Recomendação:** A, absorvendo de C as tabelas e a escala tipográfica, e de B apenas a borda de
painel nas capturas. A direção A tem a vantagem decisiva de que o layout passa a ser uma
demonstração do produto — a página prova o que o app é, em vez de descrevê-lo.

## 5. Plano de execução (quando aprovado)

1. **Conteúdo:** levantar os fatos que faltam (acesso e estado de cada fonte, lista de atalhos,
   changelog das últimas versões, campos do `store.json`) e reescrever a copy sem adjetivo de
   marketing.
2. **Esqueleto:** trilho + barra de título + grade de painéis, com navegação por âncora e estado
   ativo; sem JS novo além do necessário.
3. **Seções:** home-as-hero, tabela de fontes, diagrama de relações/ordens do universo (HTML +
   SVG, sem imagem), leitor com screenshot e controles reais de toque, painel de download,
   changelog, FAQ como lista densa.
4. **Sistema de CSS novo:** tokens (cor, espaço, raio, tipo), 8px scale, monoespaçado de dado,
   responsivo em 1080/900/640 com o trilho virando barra superior.
5. **Verificação:** comparação lado a lado com as capturas do app, contraste AA, teclado,
   `prefers-reduced-motion`, página a 360 px, e publicação em Pages + Cloudflare.

Fora de escopo nesta revisão: mudar o app, o updater ou os manifests.

## 6. Alternativas além de A, B e C

### D. Paleta de comandos / terminal
A primeira dobra é um prompt: `solo-mangas ▸` com "digite: baixar, fontes, universos, atalhos".
Digitar filtra comandos; Enter abre o bloco. O conteúdo aparece como saída em monoespaçado, com
rótulos apagados. Ctrl+K abre a paleta em qualquer ponto e o site é navegável só pelo teclado.
Custo: JS médio-alto (busca difusa, foco, acessibilidade); CSS pequeno.
Risco: no celular o teclado não existe como entrada principal e a primeira impressão pode soar
"ferramenta de dev", não leitor de mangá. Precisa de navegação de reserva.

### E. Ficha técnica / datasheet
O herói é uma ficha de produto: Plataformas, Motor, Tamanho, Fontes, +18, Licença, Hash, com
régua fina, numerais tabulares e rótulos em caixa alta. Seções agrupadas como especificação
("Desempenho", "Compatibilidade", "Conteúdo", "Atualização"), uma figura por grupo.
Custo: baixo-médio — o conteúdo já é tabular.
Risco: frio; o download se perde entre números e a página não dá vontade de ler.

### F. Manual / guia rápido
A estrutura segue tarefas, não assuntos: instalar no Windows, instalar no Android, escolher fonte,
ler, atualizar, problemas comuns. Cada tarefa tem objetivo, passos numerados, figura com chamadas
1/2/3 sobre a captura e "se aparecer X, faça Y". Assume os tropeços reais: SmartScreen, instalar
por cima, DNS que bloqueia +18, Suki sem páginas.
Custo: médio; exige anotar as capturas com marcadores (dá para fazer em CSS, sem editar imagem).
Risco: vira central de suporte; explica bem o "como" e mal o "por que baixar".

### G. Sala de leitura / biblioteca
Metáfora de estante: 14 lombadas, uma por fonte; hover puxa o livro; o leitor é uma mesa com a
página aberta; universos aparecem como séries na prateleira. Ambiente em SVG/CSS com a luz âmbar
do papel de parede sobre o azul.
Custo: alto em direção de arte; as lombadas precisam ser desenhadas (nada de capa de terceiros).
Risco: kitsch fácil, pesado no celular, e a metáfora compete com o download.

### H. Página de release / feed
Modelo de release de projeto aberto: cabeçalho com versão e selos, tabela de assets (nome, tamanho,
sha), bloco de instalação com os passos exatos, e um feed de versões com data e bullets. Links
para issues e discussões.
Custo: baixo — quase todo o conteúdo já existe e se atualiza a cada release.
Risco: agrada quem vem do GitHub e afasta quem só quer ler mangá; pouca marca.

### I. Scroll-story cinematográfico
Herói fixado e a janela do app caminhando pelas funções conforme a rolagem (home → universos →
leitor), com transições e paralaxe.
Custo: alto; ajuste fino de JS e risco de engasgo em celular modesto.
Risco: é exatamente o formato que parece "landing premium de IA" quando falta direção de arte,
e não acrescenta informação — só movimento.

## 7. Critérios e matriz

Cinco critérios, todos verificáveis: **identidade** (só existe por causa deste produto),
**prova** (mostra o produto funcionando), **celular**, **encaixe de dados** (tabelas, hashes,
changelog) e **manutenção por release**.

| Direção | Identidade | Prova | Celular | Dados | Esforço | Risco |
|---|---|---|---|---|---|---|
| A Janela do app | 5 | 5 | 4 | 5 | alto | baixo |
| B Página de mangá | 4 | 3 | 2 | 1 | alto | médio-alto |
| C Editorial | 3 | 2 | 5 | 5 | baixo | baixo |
| D Terminal | 5 | 4 | 2 | 5 | médio-alto | médio |
| E Ficha técnica | 4 | 2 | 4 | 5 | baixo | médio-baixo |
| F Manual | 3 | 3 | 4 | 4 | médio | baixo |
| G Biblioteca | 5 | 4 | 2 | 3 | alto | médio-alto |
| H Release/feed | 3 | 2 | 4 | 4 | baixo | médio |
| I Scroll-story | 4 | 5 | 3 | 2 | alto | alto |

As direções não são mutuamente exclusivas na prática:

- **A + F:** a casca é a janela do app; o bloco de instalação e os problemas comuns seguem o
  formato de manual, com passos e chamadas nas capturas.
- **A + H:** o changelog e a tabela de assets vêm do modelo de release, sem inventar texto.
- **A + E:** a ficha de download (versão, tamanho, pacote, hash) é uma ficha técnica dentro do
  painel de Configurações.
- **C + H:** se A for descartada, é a combinação mais barata e ainda assim específica.

Recomendação revisada: **A como estrutura**, com **F** no conteúdo de instalação, **H** no
changelog e **E** na ficha de download. B, G e I ficam como recursos pontuais (borda de painel,
lombadas na tabela de fontes, uma transição no leitor), nunca como estrutura.

