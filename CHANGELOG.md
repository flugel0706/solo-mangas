# Changelog

Todas as mudanças relevantes do Solo Mangás são registradas aqui.
O formato segue [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/)
e o projeto adere ao [Versionamento Semântico](https://semver.org/lang/pt-BR/).

## [2.13.4] - 2026-12-17

### Adicionado
- **Selo de capítulo novo na capa**: quando uma obra tem capítulos novos, a capa mostra `NOVO` (1) ou `+N` (vários) no canto superior esquerdo, com dica de contexto (quantidade, último capítulo e quando foi verificado). No card da grade, o selo desce abaixo do `+18` quando os dois coexistem.
- **“Continuar lendo” sinaliza qual obra atualizou**: cada card mostra o selo na capa, pílula `+N novos` na linha de meta e borda destacada; a dica informa o último capítulo encontrado.
- **Favoritos**: miniatura da capa também recebe o selo `NOVO/+N` (além do selo de texto já existente).
- **Varredura passou a cobrir o “Continuar lendo”**: além dos favoritos, a verificação checa as obras do histórico que não são favoritas (limitado às 24 mais recentes, respeita modo +18 e fontes ativas), gravando a novidade para o selo aparecer nessas obras também.

### Alterado
- **Badge lateral conta obras com novidade**: o contador da barra lateral soma favoritos e obras do “Continuar lendo” com capítulos novos.
- Após a varredura de início, a tela atual é atualizada (quando suporta refresh), refletindo os selos sem precisar navegar.

### Provas
- `dotnet build src\SoloMangas\SoloMangas.csproj -c Release -nologo` → 0 avisos, 0 erros.

## [2.13.3] - 2026-12-11

### Alterado
- **Cartão MESMO UNIVERSO recolhível e depois dos botões de leitura**: em
  universo grande a lista inteira era montada acima das ações e obrigava a
  rolar para chegar em **Continuar leitura** (caso Batman, 149 obras). Até 6
  obras abre expandido; acima disso abre recolhido, com a contagem e o botão
  **Mostrar**. O botão alterna **Mostrar**/**Recolher** e vence o automático
  pelo resto da visita. As linhas só são construídas com o cartão aberto.

### Corrigido
- **`--selftest` dava falso verde com o app aberto**: o autoteste rodava depois
  da instância única, então entregava a mensagem `activate` à instância viva e
  saía com código 0 sem montar tela nenhuma. Agora é detectado antes da
  instância e roda ao lado do app.

### Provas
- Antes/depois ao vivo com a 2.13.2 aberta: 2.13.2 saiu **0 em 1,9 s sem
  relatório**; 2.13.3 saiu **0 em 6,5 s com 12 PASS** e `TODAS AS TELAS
  MONTARAM`, sem tocar na instância aberta.
- `tests/LayoutShot`: ações antes do universo, caso 149 obras recolhido
  (`universo-recolhido.png`) e aberto ao pedir (`universo-149.png`) — `OK`;
  `tests/UniverseTest` **68/68**; `tests/KeyProbe` `TECLADO OK`; build **0
  avisos**.
- Executável **83.926.341 bytes**, SHA-256
  `9c75317104e1e03c0dc8276086189668329a45d577aadc3fb95c7ea985f24dac`.

## [2.13.2] - 2026-12-11

### Alterado
- **Busca do universo sob demanda**: abrir uma obra não dispara mais a consulta
  à fonte e à MangaDex. A seção MESMO UNIVERSO abre ociosa, com o botão
  **Procurar outras obras**; o clique mostra *"Procurando…"* e consulta.
- Universo já conhecido (varredura da tela Universos ou busca anterior) aparece
  na hora, sem rede, lido das coleções do `store.json`.

### Corrigido
- **Atalho do leitor preso à janela**: o `PreviewKeyDown` era removido no
  `Unloaded` com `Window.GetWindow(this)`, que já devolvia `null` — o handler
  sobrevivia e `M` digitado numa busca trocava o modo do leitor. Agora a janela
  é guardada no attach e solta pela mesma referência.
- Leitor fora da tela não responde a tecla nenhuma; com foco em campo de texto
  (`TextBoxBase`, `PasswordBox`, `ComboBox` editável), `C`, `M`, setas e espaço
  pertencem ao texto.

### Provas
- `tests/KeyProbe` (novo): attach/detach do handler, `M` no leitor, `M` fora do
  leitor e `M` digitando — `TECLADO OK`, saída 0.
- `tests/LayoutShot` com o estado ocioso e o estado *procurando*; `UniverseTest`
  **68/68**; `--selftest` **12 telas** (exit 0); build **0 avisos**.
- Executável **83.926.118 bytes**, SHA-256
  `46860eaff26df8bb748bff0e4f308388dbed9e9fd58c4995b5c696bf1da71413`.

## [2.13.1] - 2026-12-11

### Adicionado
- **Universos automáticos na tela Universos**: `UniverseScan.cs` varre favoritos
  e histórico (só fontes que ainda existem no app), roda a descoberta e cria os
  universos sozinho. Nada de adicionar obra por obra.
- **Progresso e controle**: linha *"Procurando universos… 3 de 7"*, botão
  **Procurar agora**, resultado válido por 6 h e gravado em `universe-scan.json`.
- **Selo UNIVERSO · AUTO** no cartão dos universos criados pelo scanner.
- **Estado honesto na seção MESMO UNIVERSO**: procurando, sem irmãs (com a lista
  de fontes consultadas) e falhou (com **Verificar de novo**). A seção não some
  mais quando a descoberta devolve zero links.

### Corrigido
- **Semente por vários títulos**: título completo, conteúdo dos parênteses,
  título alternativo e raiz. *"King Account System (It Starts with a Kingpin
  Account)"* passa a achar a semente pelo parênteses.
- **Parênteses como alias**: a cópia da mesma obra em outra fonte é descartada,
  em vez de virar uma segunda obra do universo.
- **Rótulos genéricos** (`Novel`, `Webtoon`, `Oficial`, `One-shot`) não geram
  mais semente falsa.
- Falha na descoberta agora redesenha a seção, em vez de deixá-la vazia.

### Provas
- `tests/UniverseTest` **68/68**; `tests/LayoutShot` com os três estados da tela
  Universos e os três estados da seção; UI de ponta a ponta com o `store.json`
  real: 7 obras abertas, 1 universo automático (`Overgeared`), 0 erros.
- `--selftest` 12 telas (exit 0); build 0 avisos; executável 83.925.175 bytes,
  SHA-256 `7cdc3ca729623dd36b6332391ba56df73cfb97f3a091d0757232c4a05d401d01`.

## [2.13.0] - 2026-12-10

### Adicionado
- **Universo com duas provas**: as regras de título (offline, conservadoras) e o
  **grafo tipado da MangaDex** passam a decidir juntos. A relação vem
  classificada — sequência, prequel, spin-off, paralela, alternativa, adaptação.
- **Prova do grafo**: `MangaDexGraph` lê as arestas que a obra declara
  (`sequel`, `prequel`, `spin_off`, `side_story`, `alternate_version`,
  `adaptation`, `main_story`), em três requisições por universo — semente,
  primeiro lote e segundo lote —, com 250 ms entre chamadas e cache de 10 minutos.
- **Prova do título**: raiz + marcador, com confiança declarada (`Season 2` = 80,
  número solto = 70, `(Novel)` = 65, subtítulo desconhecido = 55). Nome parecido
  e mesmo autor nunca bastam; `Berserk of Gluttony` não arrasta `Berserk`.
- **Trabalho de fã fica fora**: aresta `doujinshi` e marcador de doujinshi/fanbook
  no título são recusados antes da classificação — não entram nem como extra.
- **Selo e evidência na seção MESMO UNIVERSO**: cada obra mostra a relação e a
  linha de prova (`MangaDex: sequência`, `obra com o título raiz da franquia`).
- **Ordem de lançamento pelo ano** (`SetItemOrder`), em vez de ordem de inserção.

### Corrigido
- `SetMainWork` alternava a obra principal entre as obras a cada `Join`.
- A inferência não sobrescreve mais o rótulo corrigido pelo usuário:
  `RelationAuto` + `SetInferredRelation` só escrevem quando o rótulo anterior era
  automático.

### Provas
- `tests/UniverseTest` **63/63**: 25 regras de título sem rede, 17 do resolver,
  13 do store e 8 da MangaDex viva. Medido ao vivo em 10/12/2026: Solo Leveling →
  Ragnarok (`sequel`), Arise (`side_story`), Book Version (`alternate_version`),
  e a Novel entra pela regra de título (adaptação, 65); Tower of God com 2 obras;
  *Berserk of Gluttony* sem aresta para *Berserk*.
- Build 0 avisos · `--selftest` 12 telas (exit 0) · executável 83.919.829 bytes.

## [2.12.0 a 2.12.4] — 2026-12-09

### Adicionado
- **2.12.4** — universo descoberto na fonte da própria obra (raiz do título +
  título alternativo), seção MESMO UNIVERSO e universo automático; índice de
  capítulos em cartão com fio de 1 px entre linhas e faixas de 100.
- **2.12.3** — índice de capítulos como lista de leitura, com faixas de 100 e o
  trilho no ponto de retomada.
- **2.12.2** — Mangeek de volta à posição 01 depois de remedição (a medição
  anterior estava errada).
- **2.12.1** — filtros de gênero do Better Mangá só com formatos que têm obra.
- **2.12.0** — Better Mangá no lugar de duas fontes fora do ar, movimento de
  entrada dos cards e relógio de espera da fonte.

### Provas
- `UniverseTest` 19/19 e `LayoutShot` 3/3 irmãs (2.12.4) · `SourceBench
  --completo --adulto` com 14 fontes (2.12.2) · `SourceLive` 7/7 (2.12.1) ·
  `MotionTest` 13 medidas (2.12.0) · `--selftest` 12 telas e build 0 avisos em
  todas.

## [2.11.0] — 2026-12-04

### Adicionado
- **Universos e Coleções**: obras de uma mesma franquia ligadas por relação — principal,
  sequência, prequel, spin-off, paralela, alternativa, adaptação e extra.
- **Página da franquia** com banner, descrição, obra principal destacada e a lista
  completa das obras relacionadas.
- **Quatro ordens de leitura independentes** (lançamento, cronológica, recomendada e
  personalizada), com troca por chips, ↑ ↓ para ajustar e posição própria por obra.
- **Gerenciamento completo**: criar universo ou lista, editar nome/descrição/banner,
  adicionar obras dos favoritos e do histórico, remover, definir principal e anotar.
- **Cartão do universo na página da obra**, com atalho para a franquia.

### Alterado
- A entrada ▦ Coleções da barra lateral virou **◈ Universos**; a tela ganhou os filtros
  *Tudo*, *Universos* e *Listas*.
- O menu de coleção da obra cria universo ou lista e abre o diálogo completo.
- Listas criadas na 2.10 continuam funcionando como listas simples.

### Compatibilidade
- O `store.json` só cresceu; store antigo abre com os padrões e o backup continua válido.

## [2.10.0] — 2026-12-04

### Adicionado
- **Capítulos novos nos favoritos**: varredura em segundo plano (três consultas em
  paralelo), selo na barra lateral, na obra e no capítulo, aviso opcional do Windows
  e botão de verificação manual. A primeira varredura só grava a linha de base.
- **Coleções**: listas pessoais independentes dos favoritos, criadas pelo botão ▦ na
  obra ou na linha do favorito, com renomear, excluir e entrada no backup.
- **Filtros e ordenação** em Favoritos (*com novidade*, *em andamento*, *não lidas*)
  e em Histórico (*hoje*, *7 dias*, *30 dias*).
- Seção **Biblioteca** nas Configurações: verificar ao iniciar, avisar no Windows e
  intervalo da verificação.
- `SOLO_DATA_DIR` para apontar o `store.json` para outra pasta.

### Alterado
- O tema **Call of Duty** deu lugar ao **Azul marinho**: arte noturna de fundo, azul
  profundo, acento azul-claro e painéis translúcidos. Quem tinha "cod" salvo cai no
  tema novo em vez de voltar ao padrão.
- A película sobre o papel de parede passou a ser derivada do fundo do tema, com
  força por tema, em vez de cores fixas por nome de tema.

### Corrigido
- Timeout de uma fonte não aborta mais a varredura inteira.
- Varredura com todas as fontes falhando não marca a data e não adia a próxima tentativa.
- Resultado de cada obra é gravado durante a varredura; cancelar preserva o que já foi verificado.
- O ícone da bandeja não é recriado se a varredura terminar depois do fechamento.
- `--selftest` recusa rodar sobre o `store.json` real sem `SOLO_DATA_DIR`.

## [2.9.2] — 2026-11-20

### Adicionado
- **Suki Mangás**: catálogo próprio em português com busca, gêneros, capítulos
  e páginas servidos por uma API JSON; token de capítulo estável para
  histórico e favoritos.
- **GoMangas**: catálogo grande em português com busca, filtro por gênero,
  obra, capítulos e leitor; as páginas usam a variante de até 1080 px para
  baixar menos e abrir mais rápido.

### Alterado
- **Leitor mais rápido**: a lista de páginas do capítulo fica em cache na
  memória (1 hora) e em disco (7 dias); as primeiras páginas do capítulo e a
  lista do próximo capítulo começam a carregar antes de você chegar nelas.
- **Virtualização por índice**: as páginas próximas da tela são baixadas mesmo
  quando a altura do placeholder não bate com a imagem final; o descarte de
  bitmaps distantes continua.
- **Download e decodificação** em paralelo: até 12 imagens em rede e 6 em
  decodificação, com cache de imagens maior (400 arquivos / 96 MB).
- O próximo capítulo é emendado um pouco antes do fim do atual.
- GoMangas respeita o filtro de gênero do site (`genre=`) e mostra o total de
  obras no topo do catálogo.

### Corrigido
- Capas ausentes do GoMangas não mostram mais o placeholder do MangaLivre, que
  respondia 403 com o Referer do GoMangas; o card usa o placeholder local.
- Reabrir um capítulo não refaz a consulta da lista de páginas.

### Preservado
- Favoritos, histórico, capítulos lidos, posições de leitura e o `store.json`
  das versões 2.7, 2.8.0, 2.8.1, 2.9.0 e 2.9.1 continuam intactos.

## [2.9.1] — 2026-11-20

### Corrigido
- **Fontes em inglês removidas**: MangaRead e Mangapill não aparecem mais no
  app, na busca global nem no teste de fontes. O Solo Mangás trabalha somente
  com fontes em português.
- **MangaDex estritamente em pt-br**: o catálogo não repete mais a busca em
  inglês e a lista de capítulos não é completada com o feed `en`.
- Obra salva em favoritos ou histórico de uma fonte removida agora mostra um
  aviso claro em vez de erro ao abrir.

### Preservado
- Favoritos, histórico, capítulos lidos, posições de leitura e o `store.json`
  das versões 2.7, 2.8.0, 2.8.1 e 2.9.0 continuam intactos.

## [2.9.0] — 2026-11-20

### Adicionado
- **Duas fontes novas**: **MangaRead**, catálogo grande de mangás, manhwas e
  manhuas em inglês com a lista completa de capítulos no HTML da obra, e
  **Mangapill**, mangás em inglês com mais de mil capítulos nas séries longas.
- **Teste de fontes em Configurações**: cada fonte ganhou o botão *Testar*, que
  consulta o catálogo e mostra status e tempo de resposta na própria linha;
  *Testar todas* consulta todas em paralelo.
- **Repetição automática na busca global**: a fonte que falhou ou estourou o
  tempo é consultada de novo, com teto maior, antes de ser marcada como sem
  resposta.

### Alterado
- **MangaDex resistente a limite de requisições (429)**: as chamadas passam a
  ser espaçadas, o `Retry-After` do servidor é respeitado e a requisição é
  repetida até três vezes antes de mostrar erro.
- **MangaDex com fallback de idioma**: catálogo vazio em pt-br é repetido em
  inglês; obras com menos de três capítulos em português completam a lista com
  os capítulos em inglês, sem repetir números.
- Mensagens de erro da MangaDex agora distinguem limite de requisições,
  instabilidade do serviço e falha de TLS/rede.
- Lista de fontes em Configurações, no Sobre e no site atualizada para as oito
  fontes (seis em português e duas em inglês).

### Corrigido
- A busca global não marca mais uma fonte como "sem resposta" na primeira
  falha: ela tenta de novo com alguns segundos extras de teto.
- Status da obra no MangaRead aparece em português (Em andamento, Completo,
  Em hiato, Cancelado).

### Preservado
- Favoritos, histórico, capítulos lidos, posições de leitura e o `store.json`
  das versões 2.7, 2.8.0 e 2.8.1 continuam intactos.

## [2.8.1] — 2026-11-19

### Corrigido
- Capas da grade não carregavam mais ao rolar a página: a virtualização
  comparava a posição do card relativa ao viewport com o `VerticalOffset` do
  `ScrollViewer`, então cards visíveis eram tratados como distantes e tinham a
  capa liberada. Agora a faixa visível é calculada em coordenadas de viewport,
  com pré-carga acima/abaixo e liberação apenas muito longe da tela.
- Textos de versão em Configurações e no diálogo de erro passam a usar a
  versão da assembly, sem "2.8" fixo.

## [2.8.0] — 2026-11-19

### Adicionado
- **Tema Call of Duty** (novo padrão): foto real de fundo — *Soldier
  Silhouetted in Afghanistan*, do UK Ministry of Defence (OGL v1.0) — com
  película escura, paleta carvão/oliva, dourado, tipografia Bahnschrift,
  painéis translúcidos e linhas de visor discretas.
- Seletor de tema em **Configurações → Aparência**, alternando entre
  **Call of Duty** e **Sangue & aço**; o app reinicia sozinho para aplicar.
- **Importar backup** em Configurações: restaura favoritos, histórico,
  capítulos lidos, posições e pesquisas de um `store.json` exportado, em modo
  mescla (nada é apagado e entradas repetidas não duplicam).
- **Ordem inicial dos capítulos** configurável: último → 1º ou 1º → último,
  respeitada ao abrir qualquer obra.
- Atribuição da foto no app (**Configurações → Sobre**) e em
  `Assets/ATTRIBUTION.md`.

### Alterado
- Versão exibida no título, no rodapé da barra lateral e na janela de
  atualização vem da assembly (2.8.0), sem texto fixo.
- Cabeçalhos, barra do leitor, barras de rolagem, letras de capa e películas de
  hover passam a usar a cor de destaque do tema, sem tons vermelhos fixos.
- Botão principal do tema Call of Duty usa texto escuro sobre o dourado para
  manter o contraste.
- Textos de Ajuda/Sobre atualizados para a 2.8.

### Corrigido
- O título da janela não é mais fixo em "2.7": usa a versão real da assembly
  (2.8.0), assim como o rodapé da barra lateral.
- A preferência de ordem dos capítulos vale já na primeira abertura da obra;
  antes o leitor sempre começava em "último → 1º".
- O caractere `&` do nome "Sangue & aço" aparece corretamente no diálogo de
  confirmação da troca de tema.
- A troca de tema reinicia o app pelo próprio executável também na versão
  single-file (`Environment.ProcessPath`).
- Compatibilidade total com o `store.json` da 2.7: campos novos recebem padrão
  quando ausentes e nada existente é descartado.

## [2.7.0] — 2026-11-17

### Adicionado
- Cache de capas por URL: cada imagem é baixada uma única vez e reaproveitada
  no destaque, nos cards, em favoritos e no "Continuar lendo".
- Carregamento sob demanda: imagens só são baixadas quando entram na tela.
- Cache de disco de até 1,2 GB, com limpeza automática dos arquivos mais antigos.
- Cache de resultados da busca global por 2,5 minutos.
- Cabeçalho fixo na tela inicial, com busca, botão **Atualizar**, contador de
  obras e esqueletos de carregamento.
- Cantos arredondados reais nas capas e letra de reserva quando a fonte não
  devolve a imagem.
- Busca global progressiva: cada fonte aparece assim que responde.

### Mantido
- Favoritos, histórico e progresso de leitura intactos entre versões.
- Atualização integrada com manifesto `update.json`, SHA-256 e troca do
  executável sem apagar os dados do usuário.
