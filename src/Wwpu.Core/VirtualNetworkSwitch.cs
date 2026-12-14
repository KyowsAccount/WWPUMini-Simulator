using System;
using System.Collections.Generic;

namespace Wwpu.Core;

/// <summary>Registro de um pacote trafegado pelo switch virtual da variante Network.</summary>
public sealed record NetworkPacket(
    long Sequence,
    long Cycle,
    int FromNode,
    int ToNode,
    byte Payload,
    bool Broadcast,
    bool Dropped);

/// <summary>
/// Switch virtual de rede (Marco M6). Vive fora de <see cref="WwpuCpu"/> e acopla-se
/// externamente às portas de E/S via <see cref="StepTrace"/> e <see cref="WwpuCpu.SetInput"/>.
/// Protocolo provisório: OUT 2 = nó destino (0..N-1 ou 0xFF broadcast), OUT 1 = envia byte,
/// IN 1 = lê cabeça da fila RX (consome ao ler), IN 2 = status RX (bit 0=pronto, 1..2=origem, 4..7=fila).
/// OUT 6 fica reservado para endereçamento indireto STRX/LODX.
/// </summary>
public sealed class VirtualNetworkSwitch
{
    public const int MaxNodes = 4;
    public const int MaxQueuePerNode = 16;
    public const int MaxLogPackets = 128;
    public const byte BroadcastAddress = 0xFF;

    private readonly record struct QueuedMessage(int FromNode, byte Payload);

    private readonly WwpuCpu?[] _cpus;
    private readonly Queue<QueuedMessage>[] _rxQueues;
    private readonly byte[] _targetNodes;
    private readonly List<NetworkPacket> _packets = new List<NetworkPacket>();
    private long _sequence;

    public VirtualNetworkSwitch(int nodeCount = 2)
    {
        if (nodeCount < 2 || nodeCount > MaxNodes)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeCount), nodeCount, $"Esperado 2..{MaxNodes} nós.");
        }

        NodeCount = nodeCount;
        _cpus = new WwpuCpu?[nodeCount];
        _rxQueues = new Queue<QueuedMessage>[nodeCount];
        _targetNodes = new byte[nodeCount];

        for (int i = 0; i < nodeCount; i++)
        {
            _rxQueues[i] = new Queue<QueuedMessage>();
            _targetNodes[i] = (byte)(i == 0 ? 1 : 0);
        }
    }

    public int NodeCount { get; }

    public bool Enabled { get; set; } = true;

    public bool LoopbackEnabled { get; set; }

    public bool AutoEchoPeer { get; set; }

    public IReadOnlyList<NetworkPacket> Packets => _packets;

    public void AttachCpu(int nodeId, WwpuCpu cpu)
    {
        ValidateNode(nodeId);
        _cpus[nodeId] = cpu;
        if (Enabled)
        {
            SyncNodeInputs(nodeId);
        }
    }

    public int GetRxQueueCount(int nodeId)
    {
        ValidateNode(nodeId);
        return _rxQueues[nodeId].Count;
    }

    public byte GetTargetNode(int nodeId)
    {
        ValidateNode(nodeId);
        return _targetNodes[nodeId];
    }

    public byte GetRxStatusByte(int nodeId)
    {
        ValidateNode(nodeId);
        Queue<QueuedMessage> q = _rxQueues[nodeId];
        if (q.Count == 0)
        {
            return 0;
        }

        QueuedMessage head = q.Peek();
        int countNibble = Math.Min(15, q.Count) << 4;
        int fromBits = (head.FromNode & 0x3) << 1;
        return (byte)(countNibble | fromBits | 0x01);
    }

    /// <summary>Observa um <see cref="StepTrace"/> de um nó e roteia transmissões/leituras RX.</summary>
    public void ProcessTrace(int nodeId, StepTrace trace)
    {
        ValidateNode(nodeId);
        if (!Enabled || !trace.Executed)
        {
            return;
        }

        if (_cpus[nodeId] is { Options.Variant: not CpuVariant.Network })
        {
            return;
        }

        if (trace.Port is not { Valid: true } port)
        {
            return;
        }

        if (port.Direction == PortDirection.Output)
        {
            if (port.Port == 2)
            {
                _targetNodes[nodeId] = port.Value;
            }
            else if (port.Port == 1)
            {
                RoutePacket(nodeId, _targetNodes[nodeId], port.Value, trace.Cycle);
            }
        }
        else if (port.Direction == PortDirection.Input && port.Port == 1)
        {
            if (_rxQueues[nodeId].Count > 0)
            {
                _rxQueues[nodeId].Dequeue();
                SyncNodeInputs(nodeId);
            }
        }
    }

    /// <summary>Injeta diretamente um pacote de <paramref name="fromNode"/> para <paramref name="toNode"/>.</summary>
    public void InjectPacket(int fromNode, int toNode, byte payload, long cycle = 0)
    {
        ValidateNode(fromNode);
        if (Enabled)
        {
            RoutePacket(fromNode, toNode, payload, cycle, allowSelfInjection: true);
        }
    }

    /// <summary>Quando <see cref="AutoEchoPeer"/> está ativo, o nó par devolve os bytes recebidos ao remetente.</summary>
    public void PumpAutoEcho(int peerNodeId, long cycle = 0)
    {
        ValidateNode(peerNodeId);
        if (!Enabled || !AutoEchoPeer)
        {
            return;
        }

        Queue<QueuedMessage> q = _rxQueues[peerNodeId];
        while (q.TryDequeue(out QueuedMessage msg))
        {
            // O loopback já chegou ao remetente. Ecoá-lo realimentaria a própria fila.
            if (msg.FromNode != peerNodeId)
            {
                RoutePacket(peerNodeId, msg.FromNode, msg.Payload, cycle);
            }
        }

        SyncNodeInputs(peerNodeId);
    }

    public void ClearLog() => _packets.Clear();

    public void Reset()
    {
        _packets.Clear();
        _sequence = 0;
        for (int i = 0; i < NodeCount; i++)
        {
            _rxQueues[i].Clear();
            _targetNodes[i] = (byte)(i == 0 ? 1 : 0);
            if (Enabled)
            {
                SyncNodeInputs(i);
            }
        }
    }

    private void RoutePacket(int fromNode, int rawTarget, byte payload, long cycle, bool allowSelfInjection = false)
    {
        if (rawTarget == BroadcastAddress)
        {
            for (int dest = 0; dest < NodeCount; dest++)
            {
                if (dest == fromNode && !LoopbackEnabled)
                {
                    continue;
                }

                EnqueueToNode(fromNode, dest, payload, cycle, broadcast: true);
            }

            return;
        }

        if (rawTarget < 0 || rawTarget >= NodeCount || (rawTarget == fromNode && !LoopbackEnabled && !allowSelfInjection))
        {
            AppendLog(new NetworkPacket(++_sequence, cycle, fromNode, rawTarget, payload, false, Dropped: true));
            return;
        }

        EnqueueToNode(fromNode, rawTarget, payload, cycle, broadcast: false);
    }

    private void EnqueueToNode(int fromNode, int toNode, byte payload, long cycle, bool broadcast)
    {
        Queue<QueuedMessage> queue = _rxQueues[toNode];
        bool dropped = queue.Count >= MaxQueuePerNode;
        if (!dropped)
        {
            queue.Enqueue(new QueuedMessage(fromNode, payload));
            SyncNodeInputs(toNode);
        }

        AppendLog(new NetworkPacket(++_sequence, cycle, fromNode, toNode, payload, broadcast, dropped));
    }

    private void SyncNodeInputs(int nodeId)
    {
        WwpuCpu? cpu = _cpus[nodeId];
        if (cpu is null || cpu.Options.Variant != CpuVariant.Network)
        {
            return;
        }

        Queue<QueuedMessage> queue = _rxQueues[nodeId];
        byte headData = queue.Count > 0 ? queue.Peek().Payload : (byte)0;
        cpu.SetInput(1, headData);
        cpu.SetInput(2, GetRxStatusByte(nodeId));
    }

    private void AppendLog(NetworkPacket packet)
    {
        if (_packets.Count >= MaxLogPackets)
        {
            _packets.RemoveAt(0);
        }

        _packets.Add(packet);
    }

    private void ValidateNode(int nodeId)
    {
        if (nodeId < 0 || nodeId >= NodeCount)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeId), nodeId, $"Nó inválido (esperado 0..{NodeCount - 1}).");
        }
    }
}
