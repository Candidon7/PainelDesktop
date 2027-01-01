# Painel Desktop para Windows

Extraia o ZIP inteiro em uma pasta com permissão de escrita. Use Windows 11 x64 com .NET Desktop Runtime 10 x64. Execute PainelDesktop.exe. Se já houver uma instância aberta, use o ícone na bandeja do Windows. Para sair, clique com o botão direito e escolha Fechar painel.

## Novidades da 1.3 (beta)

**Temas em relevo.** Em Temas, escolha um dos 13 estilos em relevo ou volte ao visual anterior.

**Volume.** Clique no volume da barra. Gire o botão com a roda, arrastando em volta ou pelas setas. Em **Aplicativos**, cada programa que usa som tem sua barra: arraste, use a roda ou clique no ícone para silenciar. Aparecem até 5 programas, conforme o espaço na tela.

**Microfone.** A aba Microfone troca o microfone padrão do Windows. O botão ao lado silencia todos os microfones ligados e depois religa os que ele calou. O painel não grava nem ouve o áudio.

**Música e vídeo.** Com **YouTube no card** ligado (Geral), o card também controla o vídeo do navegador. Quando há música e vídeo, passe o mouse para ver os dois e clique na linha para levá-la ao card. Em Menus → Música, escolha Clássico, Vidro ou Vidro cristal.

**Ícones.** Em Aparência, escolha texto ou ícone para CPU e GPU e ligue ou desligue o brilho.

**Memória.** Pare o mouse no bloco de memória para ver os 5 programas que mais estão usando.

**Alerta de temperatura.** Em Geral, ligue e escolha os limites. O bloco acende em vermelho após 10 segundos no limite e apaga 3 °C abaixo dele. O aviso do Windows é opcional.

**Proteção OLED.** Em Geral. A cada 3 minutos a barra se desloca poucos pixels e, após 3 minutos sem mouse e teclado, some até você mexer neles. Controle de videogame não conta. Vem desligada.
## Personalizar
Dê dois cliques no ícone da bandeja. Ctrl+K pesquisa as seções, inclusive sem acentos. Enter abre o primeiro resultado e Esc limpa a busca. Em Geral, configure a inicialização com o Windows e os gráficos de CPU e GPU. Em Painéis, selecione uma linha para mudar sua ordem ou use o interruptor para ocultá-la.

Em Temas, escolha o destino e passe o mouse sobre as cores para experimentar na amostra. Clique para escolher. Em Aparência, Sombra e Posição, use o controle ou digite valores com vírgula ou ponto. As setas ajustam um passo. Valores inválidos ficam em vermelho e voltam ao último valor aceito quando o campo perde o foco. Aplicar exibe a prévia. Salvar e fechar grava os ajustes. Cancelar descarta a prévia.

## Barra
- CPU e GPU mostram o histórico de até 40 leituras de uso enquanto o ponteiro está sobre o painel. Afaste o mouse para rever as temperaturas. Sensores dependem da configuração local do HWiNFO.
- Jogos abre a biblioteca. Digite para filtrar ou use Ctrl+F. Esc limpa e depois fecha. Use as setas e Enter. Clique com o botão direito para favoritar. Para ordenar, limpe a busca e arraste em Todos. Gerencie os caminhos em Atalhos. Os jogos, scripts e ícones pessoais não acompanham a distribuição.
- Em Som, clique na saída desejada. A troca também afeta comunicações do Windows. Gire a roda sobre qualquer parte do card Som, sem clicar, ou sobre o controle de volume. Cada passo para cima aumenta o volume em dois pontos percentuais e cada passo para baixo diminui em dois. As setas alteram um ponto. Esc fecha.
- Spotify depende do aplicativo e da sessão de mídia do Windows. Alguns comandos dependem de spotify_cli.exe. O painel de baterias usa dados locais do WirelessBattery. O indicador Codex depende de sessões locais. Oculte integrações que você não usa.

Em Posição, escolha em qual monitor a barra aparece. Se ele for desconectado, a barra volta ao principal.

Alt+B traz a barra para a frente por 5 segundos; pressione de novo para esconder. Em jogos em tela cheia exclusiva ela pode não aparecer.

Enquanto a música toca, o bloco Spotify acende na cor da capa. Para desligar, use Geral → Luz da capa.

Gire a roda do mouse sobre o card do Spotify para mudar só o volume do Spotify. Tocando, clique no gráfico ao lado da capa para trocar o estilo: memo de voz, ponteiro ou espectro. Na janela de Volume, o clique no gráfico troca entre barras coloridas, onda e espectro.

Role a roda do mouse sobre a capa ou a barra de tempo para avançar ou voltar 5 segundos na mesma música.

## HWiNFO64 e BatteryHub

Para temperaturas e leituras da GPU fornecidas pelo HWiNFO, abra os sensores do HWiNFO64 e ative Shared Memory Support (suporte à memória compartilhada). Deixe os sensores em execução. Se as leituras sumirem, confira se o compartilhamento continua ativo. O painel ignora dados com mais de 30 segundos. Em alguns notebooks o HWiNFO deixa as leituras da GPU em branco por instantes; nesse caso o bloco GPU mantém os últimos valores por até 5 minutos. CPU, RAM, rede e espaço ocupado no disco usam dados do Windows. Quando não há nenhuma leitura da GPU pelo HWiNFO, o painel tenta mostrar a utilização do motor gráfico mais ocupado, de acordo com os contadores do Windows. As temperaturas continuam dependentes dos sensores disponíveis.

Para as baterias, mantenha o [BatteryHub](https://github.com/krisgfx9/Wireless-Device-Battery-Monitor) em execução. Antes de usar o painel, confira se o arquivo abaixo existe e é atualizado. A instalação padrão pode precisar de uma integração adicional. É necessária uma versão ou integração que atualize %LOCALAPPDATA%\WirelessBattery\status.json. O painel usa os campos updated e devices. Só aparecem dispositivos conectados com live ativo e porcentagem válida. O bloco fica oculto se os dados estiverem ausentes ou tiverem três minutos ou mais. A compatibilidade varia por dispositivo. Não é necessário mostrar os ícones do BatteryHub na barra do Windows.

## Clima (opcional)

Em Geral, escolha o estado para carregar a lista local e selecionar a capital; se quiser, troque o município. Fora do Brasil, use a busca mundial. Depois, habilite Clima em Painéis e salve. O bloco começa desligado. A busca envia o nome digitado ao Open-Meteo e, com o bloco ligado (inclusive em prévia), o painel envia as coordenadas da cidade a cada 15 minutos, ou 5 minutos após uma falha. Não usa GPS. A cidade escolhida fica salva em Preferencias.json.

Dados meteorológicos de [Open-Meteo](https://open-meteo.com/) e localidades de [GeoNames](https://www.geonames.org/). Lista de municípios de [kelvins/municipios-brasileiros](https://github.com/kelvins/municipios-brasileiros), licença MIT em Municipios-LICENSE.txt.

## Seus jogos e dados

A biblioteca começa vazia. Em Personalizar painéis → Atalhos, clique em Adicionar… para selecionar seus atalhos. Salve e feche. Use apenas arquivos de confiança.

Feche o painel pela bandeja antes de atualizar e guarde uma cópia da pasta. Preferencias.json, Biblioteca.json e Tema anterior.json podem conter caminhos e escolhas pessoais. Não publique sua pasta de uso. O indicador opcional do Codex lê dados de limite das sessões locais e começa desligado.


## Ajuda e suporte

Em Personalizar painéis → Suporte, acesse os formulários e verifique se há uma nova versão. Você pode revisar e copiar o diagnóstico antes de colar em um relato público. A cópia inclui versões, resolução, escala e categorias de falhas da sessão. O aplicativo não envia o diagnóstico automaticamente.

Em Aparência, ajuste Reflexo do cristal para controlar o brilho do acabamento Vidro cristal.
- **Visível no Win+D** (Geral, desligado por padrão): a barra continua na tela quando você mostra a área de trabalho.
