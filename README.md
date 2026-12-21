# FotoPrint

Programa para Windows que imprime fotos em tamanhos e layouts prontos: 10×15, 3×4, polaroid, pôster em várias folhas, frente e verso e recorte para a Silhouette. Feito para a MC Serviços e Variedades.

**Baixar:** [release mais recente](https://github.com/Kelven-Colombo/FotoPrint/releases/latest).

## Desenvolver

Precisa do .NET SDK 8 ou mais novo.

```powershell
dotnet test                                             # testes
dotnet run --project src/FotoPrint.App                  # abrir o programa
powershell -ExecutionPolicy Bypass -File publicar.ps1   # testa e gera dist\FotoPrint.exe
```

- `CLAUDE.md`: estrutura do código e regras de trabalho.
- `docs/ESPECIFICACAO.md`: como cada parte funciona.
- `docs/HISTORICO.md`: o que mudou em cada versão.
- `VISUAL.md`: padrão visual.
