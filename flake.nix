{
  description = "Jellyfin plugin Doorman - development environment";

  inputs.nixpkgs.url = "github:NixOS/nixpkgs/nixos-unstable";

  outputs =
    { nixpkgs, ... }:
    let
      systems = [
        "x86_64-linux"
        "aarch64-linux"
      ];
      forAllSystems = nixpkgs.lib.genAttrs systems;
    in
    {
      devShells = forAllSystems (
        system:
        let
          pkgs = nixpkgs.legacyPackages.${system};
        in
        {
          default = pkgs.mkShell {
            packages = [
              pkgs.dotnet-sdk_10
              pkgs.python3
              pkgs.curl
              pkgs.jq
              pkgs.yq-go
              pkgs.jellyfin
              pkgs.jellyfin-ffmpeg
              pkgs.sqlite

              # Linters for the scripts, the workflows and this flake.
              pkgs.shellcheck
              pkgs.actionlint
              pkgs.nixfmt
              pkgs.nixd
            ];

            DOTNET_CLI_TELEMETRY_OPTOUT = "1";
            DOTNET_NOLOGO = "1";
            DOTNET_ROOT = "${pkgs.dotnet-sdk_10}/share/dotnet";
          };
        }
      );
    };
}
