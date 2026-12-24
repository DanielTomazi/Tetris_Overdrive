# Tetris Overdrive

Tetris escrito em C# que roda direto no navegador, no computador e no celular. O código é compilado para WebAssembly com Blazor, então o resultado é um site estático, sem servidor.

![Menu com o nome do jogo montado em azulejos e os cinco modos](docs/menu.png)

O menu reúne os cinco modos e mostra seu recorde em cada um. Cada peça tem uma cor e um desenho geométrico próprios, inspirados em painéis de azulejo, o que ajuda a diferenciá-las mesmo para quem não distingue bem as cores.

## Modos

| Modo | Objetivo |
| --- | --- |
| Arcade | Pontuar usando blocos especiais, poderes e missões |
| Clássico | Resistir enquanto a velocidade aumenta |
| Sprint | Limpar 40 linhas no menor tempo |
| Ultra | Fazer o máximo de pontos em 2 minutos |
| Sobrevivência | Aguentar as linhas de lixo que sobem cada vez mais rápido |

### Arcade

![Partida no modo Arcade com missão, energia e poderes ao lado do tabuleiro](docs/arcade.png)

À esquerda ficam a peça guardada, a pontuação e a missão atual. À direita, as próximas peças e a energia. Limpar linhas e cumprir missões enche a energia, que paga três poderes: câmera lenta, trocar a peça atual por uma I e destruir as 3 linhas de baixo.

A cada cinco peças, uma traz um bloco especial, que dispara quando a linha dele é limpa:

- **Bomba:** destrói tudo até 2 blocos de distância.
- **Raio:** limpa a coluna inteira.
- **Estrela:** dá 30 de energia.

Um especial atingido por outro também dispara, formando reações em cadeia.

As imagens com o título "Demonstração" são do robô do jogo, que pode ser visto em "Ver o robô jogar".

## No celular

| Menu | Explosão no Arcade | Sobrevivência |
| --- | --- | --- |
| ![Menu no celular](docs/celular-menu.png) | ![Linhas explodindo no celular](docs/celular-demo.png) | ![Modo Sobrevivência com os botões de toque](docs/celular-sobrevivencia.png) |

O tabuleiro ocupa o maior espaço possível e os painéis vão para o lado. Dá para jogar pelos botões ou só com gestos, e os botões podem ser desligados nos ajustes. O jogo também se adapta ao celular deitado e ao tablet.

## Controles

![Tela Como jogar com os controles de teclado e de toque](docs/como-jogar.png)

A tela "Como jogar" traz todos os comandos e regras dentro do próprio jogo.

| Ação | Teclado | Toque no tabuleiro |
| --- | --- | --- |
| Mover | ← → ou A D | Arrastar para o lado |
| Girar | ↑, X ou W; Z gira ao contrário | Tocar |
| Descer mais rápido | ↓ ou S | Arrastar para baixo |
| Derrubar | Espaço | Deslizar rápido para baixo |
| Guardar a peça | C ou Shift | Deslizar para cima |
| Poderes | 1, 2 e 3 | Botões de poder |
| Pausar / reiniciar | P ou Esc / R | Botão de pausa |

## Temas, recordes e conquistas

![Partida com o tema Noite](docs/tema-noite.png)

Há três temas: Azulejo, Noite (na imagem) e Cerrado. Nos ajustes também dá para mudar volumes, velocidade do movimento lateral, vibração e efeitos visuais.

Os 5 melhores resultados de cada modo, as estatísticas e as 12 conquistas ficam salvos no próprio navegador.

## Rodar no computador

É preciso ter o [SDK do .NET 10](https://dotnet.microsoft.com/download).

```bash
dotnet watch
```

O jogo abre em http://localhost:5163 e se atualiza quando o código muda.

## Publicar na Vercel

Importe o repositório na Vercel e confirme. O [vercel.json](vercel.json) já instala o .NET, compila o projeto e aponta a pasta publicada, sem nada para preencher no painel.

## Organização do código

| Caminho | Conteúdo |
| --- | --- |
| `Game/Engine.cs` | Regras do jogo, sem dependência de tela |
| `Game/Pieces.cs` | Formatos das peças e rotações (Super Rotation System) |
| `Game/Rules.cs` | Modos, poderes e missões |
| `Game/Renderer.cs` | Desenho do tabuleiro, das peças e das partículas |
| `Game/Sound.cs` | Música e efeitos sintetizados |
| `Game/Touch.cs` | Gestos no celular |
| `Game/Bot.cs` | Robô da demonstração |
| `Game/Profile.cs` | Ajustes, recordes e conquistas |
| `App.razor` | Tela da partida e ligação entre as partes |
| `Screens/` | Menu e demais telas |
| `wwwroot/js/bridge.js` | Acesso ao canvas, ao áudio e ao teclado do navegador |

O único JavaScript é essa ponte, porque o navegador não expõe canvas e áudio diretamente ao WebAssembly. Todas as decisões do jogo são tomadas em C#.

## Autor

Daniel Tomazi de Oliveira. Distribuído sob a licença do arquivo [LICENSE](LICENSE).
