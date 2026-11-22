using System;
using System.Collections.Concurrent;
using System.Text;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace Stormfall
{
    public sealed class LobbyTransport : MonoBehaviour
    {
        public readonly ConcurrentQueue<string> Incoming=new ConcurrentQueue<string>();
        public bool Connected{get;private set;}
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void StormNetConnect(string url,string receiver);
        [DllImport("__Internal")] static extern void StormNetSend(string message);
        [DllImport("__Internal")] static extern void StormNetClose();
        [DllImport("__Internal")] static extern void StormToyProfile(string receiver);
        [DllImport("__Internal")] static extern string StormNetServer();
#else
        ClientWebSocket socket;CancellationTokenSource cancel;readonly SemaphoreSlim sending=new SemaphoreSlim(1,1);
#endif
        public void Connect(string url)
        {
            Disconnect();
            if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||(uri.Scheme!="ws"&&uri.Scheme!="wss")){OnNetworkError("联机地址无效");return;}
#if UNITY_WEBGL && !UNITY_EDITOR
            StormNetConnect(url,gameObject.name);
#else
            cancel=new CancellationTokenSource();socket=new ClientWebSocket();_=Receive(uri,socket,cancel.Token);
#endif
        }
        public string DefaultServer()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return StormNetServer();
#else
            return "ws://127.0.0.1:8787/ws";
#endif
        }
        public void Send(LobbyPacket packet)
        {
            if(!Connected)return;string json=JsonUtility.ToJson(packet);
#if UNITY_WEBGL && !UNITY_EDITOR
            StormNetSend(json);
#else
            _=SendAsync(Encoding.UTF8.GetBytes(json),socket,cancel.Token);
#endif
        }
        public void Disconnect()
        {
            Connected=false;
#if UNITY_WEBGL && !UNITY_EDITOR
            StormNetClose();
#else
            cancel?.Cancel();socket?.Abort();socket?.Dispose();socket=null;cancel?.Dispose();cancel=null;
#endif
        }
        public void RequestProfile()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            StormToyProfile(gameObject.name);
#else
            OnNetworkError("B站昵称授权仅在 TOY 容器中提供；局域网使用游戏昵称");
#endif
        }
        public void OnNetworkOpen(string unused){Connected=true;Incoming.Enqueue("{\"type\":\"connected\"}");}
        public void OnNetworkMessage(string value){Incoming.Enqueue(value);}
        public void OnNetworkClosed(string unused){Connected=false;Incoming.Enqueue("{\"type\":\"disconnected\"}");}
        public void OnNetworkError(string value){Incoming.Enqueue(JsonUtility.ToJson(new LobbyPacket{type="error",note=value}));}
        public void OnToyProfile(string json){Incoming.Enqueue(json);}
#if !(UNITY_WEBGL && !UNITY_EDITOR)
        async Task Receive(Uri uri,ClientWebSocket connection,CancellationToken token)
        {
            try
            {
                await connection.ConnectAsync(uri,token).ConfigureAwait(false);Connected=true;Incoming.Enqueue("{\"type\":\"connected\"}");
                var block=new byte[16384];
                while(connection.State==WebSocketState.Open&&!token.IsCancellationRequested)
                {
                    using(var buffer=new System.IO.MemoryStream())
                    {
                        WebSocketReceiveResult result;
                        do
                        {
                            result=await connection.ReceiveAsync(new ArraySegment<byte>(block),token).ConfigureAwait(false);
                            if(result.MessageType==WebSocketMessageType.Close)return;
                            buffer.Write(block,0,result.Count);if(buffer.Length>256*1024)throw new Exception("Network message too large");
                        }while(!result.EndOfMessage);
                        Incoming.Enqueue(Encoding.UTF8.GetString(buffer.ToArray()));
                    }
                }
            }
            catch(OperationCanceledException){}
            catch(Exception){if(!token.IsCancellationRequested)Incoming.Enqueue("{\"type\":\"error\",\"note\":\"无法连接联机服务，请检查地址与网络\"}");}
            finally{if(connection==socket){Connected=false;Incoming.Enqueue("{\"type\":\"disconnected\"}");}}
        }
        async Task SendAsync(byte[] bytes,ClientWebSocket connection,CancellationToken token)
        {
            try
            {
                await sending.WaitAsync(token).ConfigureAwait(false);
                try{if(connection?.State==WebSocketState.Open)await connection.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,token).ConfigureAwait(false);}
                finally{sending.Release();}
            }
            catch(OperationCanceledException){}
            catch(Exception){Incoming.Enqueue("{\"type\":\"error\",\"note\":\"网络发送失败，请重新连接\"}");}
        }
#endif
        void OnDestroy(){Disconnect();}
    }
}
