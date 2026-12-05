# Solo Mangás 1.2.0 (Android)

O APK alcança a versão de PC: 14 fontes, tema Azul marinho e universos com ordem de leitura. Instalar por cima da 1.1.2 preserva favoritos, histórico, progresso e posições.

## O que entra

- **8 fontes novas**: Suki Mangás, GoMangas e RebManga (livres), Hanami Heaven, HQ Brasa, Melhor Hentai, Tia Manhwa e HQ Desejo (+18). O app passa a ter as 14 do desktop — as seis +18 só aparecem com *Mostrar obras +18* ligado nos Ajustes.
- **Tema Azul marinho**: fundo azul profundo, painéis translúcidos, acento azul e texto frio, no lugar do carvão/dourado. Mesmas cores do PC, pelos mesmos nomes de recurso.
- **Universos e coleções**: lista com filtros *Tudo / Universos / Listas*, página da franquia com banner, ★ obra principal, as oito relações entre obras e as quatro ordens de leitura (lançamento, cronológica, recomendada, personalizada), com ↑ ↓ para reposicionar e ✎ para editar relação, posições e anotação. O `store.json` usa exatamente os campos do PC, então backup feito no desktop importa no celular e vice-versa.
- **Botão ▦ Coleção na obra** e cartão **◈ Universo** com atalho para a franquia.

## Ajustes e correções

- Atualizador aponta para o site oficial (`flugel0706.github.io/solo-mangas`) e cai para a Netlify se o primeiro não responder.
- Identificação do app nas requisições atualizada para `SoloMangas/1.2 (Android)`.
- Referer de imagem configurado para os oito domínios novos — capa e página carregam de CDN com bloqueio de hotlink.
- Ligar ou desligar *Mostrar obras +18* reconstrói a fileira de fontes na hora, sem precisar reabrir o app.
- O leitor agora trata também as páginas servidas por esses CDNs.

## Limites conhecidos

- **Suki Mangás**: catálogo, busca, obra e lista de capítulos funcionam. O site tirou os links das páginas do JSON público e passou a servi-los por um endpoint de sessão com URLs cifradas; abrir um capítulo mostra *Capítulo sem páginas disponíveis*. A versão de PC lê o mesmo contrato e tem a mesma limitação.
- Fontes bloqueadas por DNS filtrado (rede com controle parental, por exemplo) mostram o erro de conexão da própria fonte; não é falha do app.

## Instalação

Baixe o APK e instale por cima da versão atual — não é preciso desinstalar. Assinado com a mesma chave de sempre, então o Android aceita a atualização e mantém os dados.
