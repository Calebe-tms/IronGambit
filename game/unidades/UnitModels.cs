using System;
using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Liga o id de uma unidade ao modelo dela. Unidade nova entra aqui. "corredor@2" é a versão 2 guardada do Corredor.</summary>
public static class UnitModels
{
    public static (string Id, int Version) Split(string id) =>
        id.IndexOf('@') is > 0 and var at ? (id[..at], int.Parse(id[(at + 1)..])) : (id, 0);

    /// <summary>O arquivo do modelo de um boneco ou de uma versão dele.</summary>
    public static string ModelPath(string key)
    {
        var (id, version) = Split(key);
        return version == 0 ? $"res://assets/personagens/{id}/{id}.glb" : $"res://assets/versoes/{id}/v{version}/{id}.glb";
    }

    public static IUnitView Create(Node parent, string key, Vector3 position, Vector3 facing)
    {
        var (id, version) = Split(key);
        Node3D node;
        try
        {
            node = Build(id, ModelPath(key), position, facing);
        }
        catch (Exception e) when (version > 0)
        {
            // O código do boneco mudou e não serve mais para o modelo antigo: mostra só as animações do arquivo.
            GD.Print($"{key}: aberto sem o código próprio ({e.Message})");
            node = new RawView(key, position, facing);
        }
        parent.AddChild(node);
        return (IUnitView)node;
    }

    private static Node3D Build(string id, string path, Vector3 position, Vector3 facing) => id switch
    {
        "corredor" => new CorredorView(position, facing, path),
        "core" or "tower" or "wall" or "nest" => new BuildingView(id, position),
        _ => throw new KeyNotFoundException($"Unidade sem modelo: {id}"),
    };
}
