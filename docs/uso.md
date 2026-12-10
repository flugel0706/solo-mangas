# Uso

Guia completo do Solo Mangás. Para instalação rápida, veja o [README](../README.md).

## Instalação

O Solo Mangás é portátil: baixe `Solo-Mangas-2.9.2.exe` e execute. Não há
instalador, serviço ou driver.

- O executável é **autocontido**: não precisa de .NET nem WebView2.
- O app grava os dados em `%APPDATA%\SoloMangas\store.json`.
- A sessão Mangeek fica em `%APPDATA%\MangeekPC\session.json` (mesmo diretório
  das versões anteriores, para preservar login e leituras).
- O cache de imagens fica em `%LOCALAPPDATA%\SoloMangas\cache\img`.

Mantenha o `.exe` numa pasta em que você tenha permissão de escrita (Área de
Trabalho, Documentos, `D:\...`). O atualizador precisa substituir o próprio
arquivo; em `Arquivos de Programas` o app avisa antes de tentar.

## Primeira execução

1. Abra o app. A tela inicial carrega o catálogo da fonte selecionada.
2. Use a busca no topo ou navegue pelas seções (destaques, em alta, novidades).
3. Clique numa obra para ver sinopse, gêneros e capítulos.
4. Clique num capítulo para abrir o leitor.
5. A posição de leitura é salva automaticamente e aparece em **Continuar lendo**.

### Login Mangeek (opcional)

A fonte **Mangeek** usa a mesma conta do app Android:

1. Abra **Login** na barra lateral.
2. Clique em **Entrar com Google**.
3. Faça login na janela do próprio app.
4. O redirecionamento é interceptado, o código é trocado pelo JWT e a janela fecha.

As demais fontes não exigem conta.

## Temas

A 2.10 abre no tema escolhido na última vez — o padrão de fábrica é o Natal vermelho.
O tema **Azul marinho** usa arte noturna de fundo, azul profundo e acento azul-claro;
a arte aparece por trás dos painéis, com uma película que mantém o texto legível.
Para trocar de tema:

1. **Configurações → Aparência → Tema**.
2. Clique no botão do tema (mostra o tema atual).
3. Confirme **Sim** para reiniciar e aplicar.

A escolha fica salva em `store.json` e vale nas próximas aberturas. O tema
**Sangue & aço** é o visual vermelho/preto das versões anteriores.

## Fontes e modo +18

A barra lateral lista as fontes disponíveis. As fontes exclusivamente +18 ficam
ocultas até o modo adulto ser ligado no botão **＋18** da barra lateral ou em
**Configurações → Conteúdo +18**.

Com o modo ligado:

- obras adultas aparecem nas fontes normais que têm esse filtro;
- **Hanami Heaven**, **HQ Brasa**, **Melhor Hentai** e **MangaDex +18** entram na lista.

O filtro é global e vale para catálogo, busca, gêneros e histórico.

## Busca

- **Busca global** (padrão): consulta todas as fontes visíveis ao mesmo tempo.
  Cada fonte mostra seus resultados assim que responde, e títulos repetidos são
  agrupados. Os resultados ficam em cache por 2,5 minutos.
- **Busca por fonte**: desative a busca global em **Configurações** para consultar
  apenas a fonte atual.
- `Ctrl+F` ou `Ctrl+K` abre o catálogo com o cursor na busca.

## Leitor

Ao abrir um capítulo:

| Controle | Ação |
|---|---|
| `C` | Abre/fecha o painel de capítulos |
| `M` | Alterna webtoon (rolagem) e página a página |
| `←` / `→` | Capítulo anterior/próximo; no modo página, página anterior/próxima |
| `Espaço` / `PageDown` | Avança uma tela |
| `PageUp` | Volta uma tela |
| `Home` / `End` | Início/fim do capítulo |
| `Ctrl` + roda | Zoom |
| `A−` / `A+` | Zoom pelos botões da barra |
| `F11` | Tela cheia |
| `Esc` | Fecha o painel, sai da tela cheia ou volta |

**Leitura contínua** (Configurações → Leitor) emenda o próximo capítulo no fim
do atual, sem trocar de tela. A barra de progresso acompanha a rolagem.

**Ordem dos capítulos** (Configurações → Leitor) define como a lista abre na
página da obra: último → 1º (padrão) ou 1º → último. O botão de ordem dentro da
obra continua alternando na hora, sem alterar a preferência salva.

## Biblioteca

- **Favoritos** — coração na página da obra. Lista em **Favoritos** na barra lateral.
- **Universos e coleções** — franquias com obras relacionadas e ordens de leitura, e
  listas pessoais independentes dos favoritos. Veja abaixo.
- **Histórico** — últimas obras lidas, com capítulo e posição.
- **Continuar lendo** — retoma a obra de onde parou.
- O progresso é gravado por obra e por capítulo.

### Capítulos novos

O app consulta os favoritos em segundo plano e mostra o que saiu depois da sua
última visita:

- a barra lateral mostra o total em **♥ Favoritos · 13 novos**;
- a linha do favorito ganha o selo **13 capítulos novos**;
- dentro da obra, os capítulos lançados depois da última visita aparecem como **NOVO**;
- um balão da bandeja avisa quando a varredura encontra novidade.

A primeira consulta de uma obra só grava a linha de base — o que já existia não
conta como novidade. Abrir a obra marca a lista como vista. O botão
**↻ Verificar novidades** em Favoritos consulta tudo na hora.

O intervalo e os avisos ficam em **Configurações → Biblioteca**.

### Universos e coleções

A entrada **◈ Universos** na barra lateral guarda dois tipos de conjunto:

- **Universo** — uma franquia: as obras ficam ligadas por relação e ganham quatro
  ordens de leitura.
- **Lista** — um agrupamento simples, como "Quero ler" ou "Manhwas coreanos".

A mesma obra pode estar em quantos universos e listas quiser, e não precisa estar nos
favoritos. Nada é copiado: o conjunto guarda só a referência `fonte:id`, então
capítulos, progresso, lidos, favoritos e histórico continuam sendo os mesmos.

**Universo automático (2.13.0)**

Ao abrir uma obra, o app dispara duas buscas em paralelo: o catálogo da fonte (pela
raiz do título e pelo título alternativo) e o grafo de relações da MangaDex. Só entra
no universo o que uma das duas provas sustenta:

- **título** — mesma raiz + marcador conhecido: `Season 2` e `Parte 2` viram
  sequência, `Prequel` vira prequel, `Gaiden` vira spin-off, `(Novel)` vira adaptação;
- **grafo** — a aresta que a obra declara na MangaDex: `sequel`, `prequel`,
  `spin_off`, `side_story`, `alternate_version`, `adaptation`, `main_story`.

Mesmo autor, nome parecido e obra vizinha **não** bastam; doujinshi e fan work ficam
fora. Sem prova, a seção **MESMO UNIVERSO** não aparece. Quando aparece, cada obra traz
o selo da relação e a linha de prova (`MangaDex: sequência`, `título: Season 2`).

O universo criado pelo app é marcado como automático: a segunda abertura não duplica,
obra nova da franquia entra sozinha e a principal é a obra com o título exato da raiz
— se você abriu uma derivada, como *Solo Leveling: Arise*, a principal é *Solo
Leveling*. A relação inferida pode ser corrigida pelo **✎**; a sua correção vence e
não é desfeita na próxima abertura. Universo ou lista criados à mão nunca são editados
pelo app.

**Criar**

1. **◈ Universos** na barra lateral, depois **＋ Novo**.
2. Escolha o tipo, dê um nome e, se quiser, uma descrição e um banner.
3. **＋ Adicionar obras** busca nos favoritos e no histórico, com busca por título.
4. Na página da obra, **▦ Coleção** marca e desmarca em cada conjunto, e cria um novo
   ali mesmo. Nas linhas de Favoritos, o botão **▦** faz o mesmo.

**Página da franquia**

Banner (ou a capa da obra principal, quando não há banner), nome, descrição e a lista
das obras com número, capa, fonte, relação e anotação.

**Relações** — nos conjuntos manuais são escolhidas por você; no universo automático
vêm inferidas pelas duas provas e podem ser corrigidas:

| Relação | Sentido |
|---|---|
| Principal | A obra de entrada do universo |
| Sequência | Continua os acontecimentos da anterior |
| Prequel | Acontece antes da obra principal |
| Spin-off | Deriva de outra obra, com outro foco |
| História paralela | Corre no mesmo tempo de outra obra |
| História alternativa | Reconta a mesma história por outro caminho |
| Adaptação | Versão em outro formato, ou adaptada de outra obra |
| Extra | Volume extra, oneshot ou brinde |

Marcar **Principal** também define a obra principal, destacada com **★**. Só uma pode
ser principal por vez, e trocar a relação limpa o selo. O destaque não força a obra
para o topo — a ordem cronológica pode começar numa prequel.

**Quatro ordens de leitura**

Lançamento, cronológica, recomendada e personalizada são independentes: cada obra
guarda uma posição em cada uma. Os chips no topo trocam a ordem ativa e a escolha fica
salva; **↑ ↓** movem a obra na ordem que está na tela. O diálogo **✎** edita a relação,
as quatro posições e uma anotação livre. Obra nova entra no fim de todas as ordens.

Conjunto vindo de uma versão anterior ganha 1..n pela data de inserção na primeira vez
que for aberto.

**Editar e excluir** — **✎** no card ou na página muda nome, tipo, descrição e banner.
Excluir um conjunto não apaga favoritos, histórico nem progresso. Universos e coleções
entram no backup e são mesclados por nome ao restaurar.

### Filtros

- **Favoritos**: *Todos*, *Com novidade*, *Em andamento* e *Não lidas*, com contagem em cada chip.
  A ordem alterna entre recentes, A–Z e mais novidades.
- **Histórico**: *Tudo*, *Hoje*, *7 dias* e *30 dias*, com ordem recentes ou A–Z.

## Configurações

| Opção | Efeito |
|---|---|
| Tema | Azul marinho (arte noturna), Sangue & aço (clássico) ou Natal vermelho (neve) |
| Conteúdo +18 | Libera obras e fontes adultas |
| Título preferido | Português ou nome original, quando a fonte oferece os dois |
| Busca global | Consulta todas as fontes de uma vez |
| Leitura contínua | Emenda o próximo capítulo no fim do atual |
| Largura da página | Automática, compacta, confortável ou ampla |
| Modo de leitura | Webtoon ou página a página |
| Ordem dos capítulos | Último → 1º ou 1º → último ao abrir a obra |
| Pasta de dados | Abre `%APPDATA%\SoloMangas` no Explorer |
| Backup dos dados | Exporta favoritos, histórico, posições e preferências em JSON |
| Restaurar backup | Importa um JSON exportado e mescla os dados |
| Cache de imagens | Mostra o tamanho e permite limpar |
| Histórico / favoritos | Limpeza com confirmação |
| Verificar atualizações | Abre a janela de atualização |
| Verificar ao iniciar | Consulta a origem em segundo plano ao abrir |
| Origem das atualizações | URL, pasta ou manifesto local |
| Verificar novidades ao iniciar | Consulta os favoritos em segundo plano ao abrir |
| Avisar no Windows | Balão da bandeja quando aparece capítulo novo |
| Intervalo da verificação | 1, 3, 6, 12 ou 24 horas entre varreduras automáticas |
| Fontes | Ativa/desativa fontes individuais |

## Dados e backup

| Caminho | Conteúdo |
|---|---|
| `%APPDATA%\SoloMangas\store.json` | Estado completo (favoritos, histórico, buscas, posições, configurações) |
| `%APPDATA%\MangeekPC\session.json` | Token e dados da conta Mangeek |
| `%LOCALAPPDATA%\SoloMangas\cache\img` | Cache de imagens |

A variável de ambiente `SOLO_DATA_DIR` aponta o `store.json` para outra pasta, útil
para levar favoritos, universos e coleções num pendrive junto com o executável.

O backup em **Configurações → Backup dos dados** copia o `store.json` para o
arquivo escolhido. Para restaurar, use **Configurações → Restaurar backup** e
escolha o JSON: o app mescla favoritos, histórico, lidos, posições, pesquisas,
universos e coleções, sem apagar o que já existe nem duplicar entradas. Também é
possível fechar o app e copiar o backup de volta para `%APPDATA%\SoloMangas\store.json`.

## Solução de problemas

**Uma fonte não carrega**
A fonte pode estar fora do ar, com Cloudflare ou mudado o layout. Teste outra
fonte e veja o log com `SOLO_DEBUG=1` (arquivo `%TEMP%\solo2.log`).

**A capa fica sem imagem**
O app mostra uma letra de reserva quando a fonte não devolve a imagem. Limpar o
cache em Configurações e reabrir a obra costuma resolver.

**O app não atualiza**
Confira a origem em Configurações → Atualizações. O manifesto precisa estar
acessível e o `sha256` precisa bater com o arquivo. Se a pasta do executável não
for gravável, mova o app para outra pasta.

**A leitura não continua de onde parou**
Verifique se o `store.json` está gravável e se o histórico não foi limpo. O app
salva a posição de forma agendada; fechar à força logo após rolar pode perder
os últimos segundos.

**Antivírus reclama do executável**
O app baixa imagens e se auto-atualiza, comportamentos que podem disparar
heurística. O código é aberto; compile você mesmo e confira o hash publicado.
