<div align="center">

<img src="site/assets/logo.png" width="96" alt="Solo Mangás">

# Solo Mangás

**Leitor nativo de mangás, manhwas e manhuas para Windows e Android.**

[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](#requisitos)
[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)](#requisitos)
[![x64](https://img.shields.io/badge/arquitetura-x64-64748b)](#requisitos)
[![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-22c55e)](LICENSE)

[Download](#download) · [Site](https://solo-mangas.pages.dev/) · [Recursos](#recursos) · [Fontes](#fontes) · [Atualizações](#atualizações-integradas) · [Compilar](#compilar-do-c%C3%B3digo-fonte) · [FAQ](docs/faq.md)

<img src="site/assets/screenshots/home.png" alt="Tela inicial do Solo Mangás com o tema Azul marinho" width="900">

</div>

---

**Solo Mangás** é um leitor de mangás para Windows feito em **C# / .NET 8 / WPF**. É um executável único, portátil, sem instalador e sem anúncios dentro do app.

Favoritos, histórico e posição de leitura ficam no seu computador (`store.json`), sem conta e sem servidor. A versão Android é um APK assinado em Kotlin com as mesmas fontes públicas.

## Download

A versão pronta fica na página de **[Releases](releases/latest)**.

| Edição | Arquivo | Tamanho | Requisito |
|---|---|---|---|
| Windows x64 | `Solo-Mangas-2.13.3.exe` | ~84 MB | Windows 10/11 x64 - nada para instalar |
| Android | `Solo-Mangas-1.3.1-android.apk` | ~3,9 MB | Android 7.0+ — instalação manual |

> O executável é autocontido: não precisa de .NET nem de runtime para instalar. O APK é universal, assinado e não depende do Play Store.

**Verificar o hash (PowerShell):**

```powershell
Get-FileHash .\Solo-Mangas-2.13.3.exe -Algorithm SHA256
Get-FileHash .\Solo-Mangas-1.3.1-android.apk -Algorithm SHA256
```

O hash e o tamanho de cada versão ficam na release e no `update.json`.

## Recursos

### Aparência
- Três temas: **Azul marinho** (novo na 2.10), **Sangue & aço** (visual clássico) e
  **Natal vermelho** (novo na 2.9.6).
- O tema Azul marinho usa arte noturna de fundo, paleta de azul profundo com acento
  azul-claro e painéis translúcidos — a arte aparece por trás da interface.
- O tema Natal vermelho usa uma foto real de inverno (Wikimedia Commons, CC0),
  paleta de vinho/carmim com dourado, tipografia Georgia e neve animada por cima
  da interface — a neve some sozinha dentro do leitor. Pode ser desligada em
  **Configurações → Aparência**.
- Troca em **Configurações → Aparência**; o app reinicia para aplicar.
- **Movimento**: os cards entram em onda (22 ms de atraso por posição, 260 ms de
  subida) e a troca de página desliza 9 px em 200 ms. Fica em
  **Configurações → Aparência → Movimento** e vale na hora. O app não herda o
  "Efeitos de animação" do Windows: nesta máquina ele está desligado, e herdar
  isso deixaria o app estático mesmo com a animação pedida.

### Catálogo e busca
- Sete fontes em português: **Better Mangá**, **Manhastro**, **MangaDex**, **MangaFlix**, **MangaLivre**, **GoMangas** e **RebManga**.
- Seis fontes exclusivamente +18 liberadas com o modo adulto: **Hanami Heaven**, **HQ Brasa**, **Melhor Hentai**, **Tia Manhwa**, **HQ Desejo** e **MangaDex +18**.
- Busca global consulta todas as fontes visíveis de uma vez e agrupa títulos repetidos; cada fonte aparece assim que responde.
- Fonte lenta mostra cronômetro a partir de 0,8 s e oferece **Próxima fonte** a partir de 4 s — esperar sem saber quanto falta é o que faz o app parecer travado.
- Fonte que falhou ou estourou o tempo é consultada de novo antes de ser marcada como sem resposta.
- Cache de resultados de busca por 2,5 minutos.
- Gêneros por fonte, catálogo paginado e destaques na tela inicial.

### Resiliência das fontes
- **MangaDex** espaça as requisições, respeita o `Retry-After` em 429 e repete até três vezes antes de mostrar erro.
- Catálogo e capítulos da MangaDex são somente em pt-br; nada de fallback para inglês.
- **Configurações → Fontes** tem *Testar* em cada fonte (status, tempo e obras) e *Testar todas* em paralelo.
- Mensagens de erro distinguem limite de requisições, serviço instável e falha de TLS/rede.

### Leitor
- Rolagem contínua (webtoon) ou página a página.
- Leitura contínua: emenda o próximo capítulo no fim do atual.
- A lista de páginas fica em cache (memória + disco) e o próximo capítulo já é
  pré-carregado antes de você chegar ao fim.
- As primeiras páginas do capítulo começam a baixar junto com a montagem da
  tela, em vez de esperar o primeiro evento de rolagem.
- Zoom por `Ctrl` + roda ou botões `A−` / `A+`.
- Tela cheia real (`F11`), com barra de tarefas e moldura escondidas.
- Barra de progresso, seletor de capítulos, capítulo anterior/próximo.
- Modo imersivo no leitor, com atalhos de teclado.

### Biblioteca
- Favoritos, histórico e posição de leitura por obra.
- **Capítulos novos**: o app consulta os favoritos em segundo plano e marca o que
  saiu depois da última visita — selo na barra lateral, na obra e no capítulo, com
  aviso opcional do Windows.
- **Universos**: obras de uma mesma franquia ligadas por relação (principal, sequência,
  prequel, spin-off, paralela, alternativa, adaptação, extra), com página da franquia,
  banner e quatro ordens de leitura - lançamento, cronológica, recomendada e personalizada.
  As obras continuam sendo as mesmas da biblioteca.
- **Universo automático (2.13)**: na tela Universos o app varre a biblioteca sozinho; na obra, a busca só roda no botão **Procurar outras obras**. A relação é classificada com
  relação com **duas provas independentes** - as regras de título (raiz + marcador) e
  as arestas tipadas do grafo da MangaDex (`sequel`, `prequel`, `spin_off`,
  `side_story`, `adaptation`). Mesmo autor ou nome parecido não associa sozinho;
  doujinshi e fan work ficam fora; sem irmãs, a seção MESMO UNIVERSO diz o que foi consultado em vez de sumir, e o cartão fica depois dos botões de leitura, recolhido quando o universo é grande.
  Universo manual nunca é editado, e a correção de relação feita por você vence a
  inferência.
- **Coleções**: listas pessoais independentes dos favoritos, criadas pelo botão ▦
  na obra ou na linha do favorito, e incluídas no backup.
- Filtros e ordenação em Favoritos (*com novidade*, *em andamento*, *não lidas*) e
  em Histórico (*hoje*, *7 dias*, *30 dias*).
- Continuação de onde parou, inclusive entre capítulos.
- Backup dos dados em JSON e restauração pelo próprio app (**Importar backup**),
  com mescla de favoritos, histórico, lidos, posições, pesquisas e coleções.
- Ordem inicial dos capítulos configurável (último → 1º ou 1º → último).
- Modo +18 global com fontes adultas separadas.

### Desempenho
- Cada capa é baixada **uma única vez** e reaproveitada no destaque, nos cards, em favoritos e no "Continuar lendo".
- Imagens carregam só quando entram na tela, com cache em disco de até **1,2 GB** e limpeza automática dos arquivos mais antigos.
- Cache de capas em memória com limite de pixels e LRU.
- Conversão AVIF/HEIF em cache separado (Magick.NET).
- Download e decodificação com limites independentes: a rede não espera a CPU.
- Até 12 downloads simultâneos e 6 decodificações em paralelo; reabrir um
  capítulo reaproveita a lista de páginas em vez de consultar a fonte de novo.

### Atualizações
- O app verifica, baixa e instala versões novas sozinho.
- SHA-256 conferido contra o manifesto `update.json`; hash diferente cancela a atualização.
- O executável é trocado por uma segunda instância (`--apply-update`) e o app reabre atualizado.
- Favoritos, histórico e configurações nunca são apagados.

## Fontes

| Fonte | Catálogo | Busca | Gêneros | +18 | Login |
|---|---|---|---|---|---|
| **Mangeek** | API JSON assinada | sim | do site | sim | **sim (Google)** |
| **Better Mangá** | API JSON aberta | sim | formatos | sim | não |
| **Manhastro** | API pública | sim | 46 gêneros | sim | não |
| **MangaDex** | API pública (PT-BR) | sim | traduzidos | sim | não |
| **MangaFlix** | SSR + API pública | sim | 54 categorias | sim | não |
| **MangaLivre** | WordPress + Slimeread | sim | 9 gêneros | sim | não |
| **GoMangas** | Next.js (SSR) | sim | 27 gêneros | sim | não |
| **RebManga** | WordPress (MangaVerse) | sim | do site | não | não |
| **Hanami Heaven** | Madara | sim | do site | só +18 | não |
| **HQ Brasa** | catálogo próprio | sim | do site | só +18 | não |
| **Melhor Hentai** | WordPress | sim | do site | só +18 | não |
| **Tia Manhwa** | Madara | sim | do site | só +18 | não |
| **HQ Desejo** | catálogo próprio | sim | do site | só +18 | não |
| **MangaDex +18** | API pública | sim | traduzidos | só +18 | não |

O **Mangeek** voltou ao primeiro lugar na 2.12.2: a API responde em `http://` e
exige a assinatura `nonce`+`md5` que o app original gera — sem ela, toda rota
devolve 404, e foi por isso que a primeira medição de 09/12/2026 o deu como fora
do ar. O **Suki Mangás**, não: não atende nem o catálogo desde 09/12/2026, e
continua compilado, fora do registro. Quem tinha `suki` salvo como última fonte
cai automaticamente na primeira fonte visível. O fluxo de login só é montado
quando alguma fonte declara `SupportsLogin` — hoje só o Mangeek.

Medição de catálogo em 09/12/2026 e detalhes de cada adaptador em
**[docs/fontes.md](docs/fontes.md)**.

## Atalhos

| Onde | Tecla | Ação |
|---|---|---|
| App | `Ctrl+F` / `Ctrl+K` | Abrir catálogo e focar a busca |
| App | `Ctrl+H` | Histórico |
| App | `Ctrl+,` | Configurações |
| App | `Alt+←` / botão lateral do mouse | Voltar |
| App | `F11` | Tela cheia |
| App | `Esc` | Sair da tela cheia |
| Leitor | `C` | Painel de capítulos |
| Leitor | `M` | Alternar webtoon / página a página |
| Leitor | `←` / `→` | Capítulo anterior / próximo (ou página, no modo página) |
| Leitor | `Espaço` / `PageDown` | Avançar |
| Leitor | `PageUp` | Voltar |
| Leitor | `Home` / `End` | Início / fim |
| Leitor | `Ctrl` + roda | Zoom |
| Leitor | `Esc` | Fechar painel / voltar |

## Onde ficam os dados

| Caminho | Conteúdo |
|---|---|
| `%APPDATA%\SoloMangas\store.json` | Favoritos, histórico, buscas, posições e configurações |
| `%APPDATA%\MangeekPC\session.json` | Sessão da conta Mangeek, criptografada com DPAPI desde a 2.9.3 |
| `%LOCALAPPDATA%\SoloMangas\cache\img` | Cache de capas e páginas (até 1,2 GB) |

A pasta de dados pode ser aberta em **Configurações → Pasta de dados**. O backup em JSON fica em **Configurações → Backup dos dados**, e a restauração em **Configurações → Restaurar backup**.

## Atualizações integradas

A partir da 2.5.0 o app lê um manifesto `update.json` (ao lado do exe, numa pasta de rede ou numa URL), compara a versão e oferece **Baixar e instalar**. O download vai para `%TEMP%\SoloMangas-update`, o SHA-256 é conferido e o executável é substituído por uma segunda instância do próprio app.

Configuração em **Configurações → Atualizações → Origem das atualizações**:

- vazio — usa `update.json` ao lado do executável;
- pasta local/rede (`D:\SoloMangas`, `\\nas\solo`) — usa `<pasta>\update.json`;
- URL (`https://exemplo.com/solo`) — usa `https://exemplo.com/solo/update.json`.

O manifesto publicado nesta release está em **[update.json](https://github.com/flugel0706/solo-mangas/releases/latest/download/update.json)**. Guia completo em **[docs/atualizacoes.md](docs/atualizacoes.md)**.

A partir da **2.9.3** o manifesto precisa ser servido por **HTTPS** e vir acompanhado de `update.json.sig` (RSA-2048/SHA-256). Sem assinatura válida o app recusa a atualização antes de baixar qualquer coisa, e o `sha256` do executável passa a ser obrigatório. Para assinar:

```powershell
.\scripts\new-update-key.ps1                          # uma vez: gera a chave privada em %APPDATA%\SoloMangas
.\scripts\sign-update.ps1 -Manifest .\site\update.json # gera site\update.json.sig
```

A chave privada nunca vai para o repositório. Detalhes em **[docs/security-2.9.3.md](docs/security-2.9.3.md)**.

## Login Mangeek (ativo desde a 2.12.2)

> O Mangeek voltou ao registro em 01 na 2.12.2, e é a única fonte que declara
> `SupportsLogin` — é ele que monta o botão **Conta**. O que eu medi como "fora
> do ar" era `https://` (porta 443 fechada) e a rota sem `nonce`: a API usa
> `http://` e assinatura. Sem login, catálogo, busca, ficha e leitura funcionam.

1. **Entrar com Google** abre a janela de login do próprio app (WebView2) na escolha de conta do Google.
2. Ao escolher a conta, o Google redireciona para `https://geekstations.com.br/api/v1/oauth/google/callback?code=...`. Esse host não responde na porta 443, então a navegação é **cancelada antes de sair para a rede**: o app lê o `code` da própria URL e faz a troca por HTTP, direto no backend.
3. O token é validado em `/me` antes de ser gravado. A janela fecha sozinha e a tela de conta se atualiza, sem copiar link.
4. A sessão fica em `%APPDATA%\MangeekPC\session.json`, criptografada com DPAPI; token inválido não vira sessão. O WebView2 guarda os cookies do Google em `%APPDATA%\SoloMangas\WebView2-login`, então o primeiro login pede a senha e os seguintes são um clique.
5. O campo **Entrar com link** continua disponível como reserva: aceita o link `mangeek://...`, o token JWT ou o `code 4/...`. Também é o caminho automático quando o WebView2 não está instalado no Windows.
6. O servidor do Mangeek ainda não responde em `https://` (porta 443). Enquanto isso, o app usa HTTP e avisa na tela de login. Em **Configurações → Segurança** é possível trocar a base da API e ligar **Exigir HTTPS**, que bloqueia o envio do token enquanto a conexão não for TLS.

O app também registra o esquema `mangeek://` em `HKCU\Software\Classes\mangeek` (por usuário, sem admin) e é de instância única: quando o servidor passar a responder em HTTPS, o callback `mangeek://` entrega o login na janela já aberta, e abrir o executável de novo só traz a janela existente para a frente.

## Requisitos

- Windows 10 ou Windows 11, x64
- Android 7.0 ou mais novo para o APK
- Para usar o executável: nada além do Windows
- Para compilar: [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0) e Windows

## Compilar do código-fonte

```powershell
# Publicar o executável único autocontido
dotnet publish src/SoloMangas/SoloMangas.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -o dist
```

Ou use o script pronto:

```powershell
.\scripts\build.ps1                 # publica em dist/
.\scripts\build.ps1 -SkipBuild      # só confere o executável já publicado
```

O resultado é `dist\SoloMangas.exe` (~83 MB, um arquivo). Instruções completas em **[docs/compilacao.md](docs/compilacao.md)**.

## Estrutura do projeto

```text
solo-mangas/
├─ src/
│  ├─ SoloMangas/            app WPF (.NET 8)
│  │  ├─ Program.cs          entrada e modo --apply-update
│  │  ├─ MainWindow.cs       shell, navegação, barra lateral, tela cheia
│  │  ├─ Pages/              Home, Catálogo, Obra, Leitor, Favoritos, Histórico, Login, Configurações
│  │  ├─ Sources/            adaptadores de cada fonte
│  │  ├─ ImageLoader.cs      download, decodificação e cache de imagens
│  │  ├─ UpdateService.cs    manifesto, download, SHA-256 e troca do exe
│  │  ├─ UpdateWindow.cs     janela "Atualizações — Solo Mangás"
│  │  ├─ LocalStore.cs       favoritos, histórico, posições e configurações
│  │  └─ ...
│  └─ Shared/                APIs Mangeek/Manhastro/Ler Mangá, HTTP, sessão e caminhos
├─ site/                     landing page (screenshots, update.json)
├─ docs/                     uso, fontes, atualizações, compilação, arquitetura e FAQ
├─ scripts/                  build e publicação (GitHub Releases, Pages e Cloudflare)
└─ .github/workflows/        CI e release automática por tag
```

Mais detalhes em **[docs/arquitetura.md](docs/arquitetura.md)**.

## Aviso

O projeto não hospeda conteúdo: ele apenas exibe o que as APIs e os sites públicos das fontes servem. Nada de paywall ou assinatura é contornado — capítulos pagos continuam pagos. As obras exibidas pertencem aos seus autores e às fontes originais.

## Contribuindo

Leia **[CONTRIBUTING.md](CONTRIBUTING.md)**. Para vulnerabilidades, veja **[SECURITY.md](SECURITY.md)**.

## Licença

[MIT](LICENSE) © 2026 Solo Mangás


