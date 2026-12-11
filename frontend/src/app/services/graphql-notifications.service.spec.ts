/* eslint-disable @typescript-eslint/no-explicit-any */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { environment } from '../../environments/environment';
import {
    ImagePreviewDto,
    LinkPreviewDto,
    MessageDto,
} from '../api-client/api-client';
import { NotificationsDocument } from '../graphql/generated/notifications';
import { GraphqlNotificationsService } from './graphql-notifications.service';
import { SessionService } from './session.service';

// The server side of a WebSocket, so the real graphql-ws client runs against it
class FakeWebSocket {
    static readonly CONNECTING = 0;
    static readonly OPEN = 1;
    static readonly CLOSING = 2;
    static readonly CLOSED = 3;
    static instances: FakeWebSocket[] = [];

    readyState = FakeWebSocket.CONNECTING;
    sent: any[] = [];
    onopen?: () => void;
    onclose?: (event: { code: number; reason: string }) => void;
    onerror?: (event: unknown) => void;
    onmessage?: (event: { data: string }) => void;

    constructor(
        readonly url: string,
        readonly protocol: string,
    ) {
        FakeWebSocket.instances.push(this);
    }

    send(data: string): void {
        this.sent.push(JSON.parse(data));
    }

    close(code = 1000, reason = ''): void {
        if (this.readyState === FakeWebSocket.CLOSED) {
            return;
        }

        this.readyState = FakeWebSocket.CLOSED;
        queueMicrotask(() => this.onclose?.({ code, reason }));
    }

    open(): void {
        this.readyState = FakeWebSocket.OPEN;
        this.onopen?.();
    }

    receive(message: object): void {
        this.onmessage?.({ data: JSON.stringify(message) });
    }

    // What a browser does when the connection cannot be made or is lost
    drop(code = 1006): void {
        this.onerror?.({ type: 'error' });
        this.close(code);
    }
}

describe('GraphqlNotificationsService', () => {
    const interval = environment.services.notifications.connectionInterval;

    let service: GraphqlNotificationsService;
    let sessionLost: Subject<void>;
    let sessionService: {
        ensureAccess: ReturnType<typeof vi.fn>;
        refresh: ReturnType<typeof vi.fn>;
        sessionLost: Subject<void>;
    };
    let handlers: ReturnType<typeof vi.fn>[];

    beforeEach(() => {
        vi.useFakeTimers();
        vi.stubGlobal('WebSocket', FakeWebSocket);
        vi.spyOn(console, 'log').mockImplementation(() => undefined);
        FakeWebSocket.instances = [];

        sessionLost = new Subject<void>();
        sessionService = {
            ensureAccess: vi.fn().mockResolvedValue(true),
            refresh: vi.fn().mockResolvedValue(true),
            sessionLost,
        };

        TestBed.configureTestingModule({
            providers: [{ provide: SessionService, useValue: sessionService }],
        });
        service = TestBed.inject(GraphqlNotificationsService);
        handlers = [vi.fn(), vi.fn(), vi.fn(), vi.fn(), vi.fn()];
    });

    afterEach(() => {
        service.removeHandlers();
        vi.useRealTimers();
        vi.unstubAllGlobals();
        vi.restoreAllMocks();
    });

    const tick = (milliseconds = 0) =>
        vi.advanceTimersByTimeAsync(milliseconds);

    const init = async () => {
        await service.init(
            handlers[0] as any,
            handlers[1] as any,
            handlers[2] as any,
            handlers[3] as any,
            handlers[4] as any,
        );
        await tick();
    };

    const sockets = () => FakeWebSocket.instances;
    const latest = () => sockets()[sockets().length - 1];

    const accept = async (socket: FakeWebSocket) => {
        socket.open();
        await tick();
        socket.receive({ type: 'connection_ack' });
        await tick();
    };

    const subscriptionOf = (socket: FakeWebSocket) =>
        socket.sent.find((message) => message.type === 'subscribe');

    const push = (notification: object) =>
        latest().receive({
            id: subscriptionOf(latest()).id,
            type: 'next',
            payload: { data: { notifications: notification } },
        });

    it('should connect to the notifications address and subscribe', async () => {
        await init();
        await accept(latest());

        expect(latest().url).toBe(
            environment.services.notifications.url.replace(/^http/, 'ws'),
        );
        expect(latest().protocol).toBe('graphql-transport-ws');
        // the browser sends the session cookie itself, so no token is passed
        expect(latest().sent[0]).toEqual({ type: 'connection_init' });
        expect(subscriptionOf(latest()).payload.query).toBe(
            NotificationsDocument.toString(),
        );
    });

    it.each([
        ['Message', 0, MessageDto],
        ['LinkPreview', 1, LinkPreviewDto],
        ['ImagePreview', 2, ImagePreviewDto],
        ['IncomingCall', 3, Object],
        ['EstablishConnection', 4, Object],
    ])('should pass %s to its handler only', async (type, index, dtoClass) => {
        await init();
        await accept(latest());

        push({ __typename: type, chatId: 'chat-1', url: null, text: null });

        expect(handlers[index]).toHaveBeenCalledTimes(1);
        const payload = handlers[index].mock.calls[0][0];
        expect(payload).toBeInstanceOf(dtoClass);
        expect(payload.chatId).toBe('chat-1');
        expect(payload.__typename).toBeUndefined();
        expect(payload.url ?? payload.text).toBeUndefined();
        expect(handlers.reduce((sum, x) => sum + x.mock.calls.length, 0)).toBe(
            1,
        );
    });

    it('should stay connected when a handler throws', async () => {
        vi.spyOn(console, 'error').mockImplementation(() => undefined);
        handlers[0].mockImplementationOnce(() => {
            throw new Error('handler');
        });
        await init();
        await accept(latest());

        push({ __typename: 'Message', id: '1' });
        push({ __typename: 'Message', id: '2' });
        await tick();

        expect(latest().readyState).toBe(FakeWebSocket.OPEN);
        expect(handlers[0]).toHaveBeenCalledTimes(2);
    });

    it('should connect once when initialised twice', async () => {
        await Promise.all([init(), init()]);
        await accept(latest());
        await init();

        expect(sockets()).toHaveLength(1);
    });

    it('should not connect when the session is over, and connect when asked again', async () => {
        sessionService.ensureAccess.mockResolvedValueOnce(false);

        await init();
        expect(sockets()).toHaveLength(0);

        await init();
        expect(sockets()).toHaveLength(1);
    });

    it('should renew if needed and reconnect after the interval when the connection drops', async () => {
        await init();
        await accept(latest());
        sessionService.ensureAccess.mockClear();

        latest().drop();
        await tick(interval - 1);
        expect(sockets()).toHaveLength(1);
        await tick(1);

        expect(sockets()).toHaveLength(2);
        expect(sessionService.ensureAccess).toHaveBeenCalledTimes(1);
        expect(sessionService.refresh).not.toHaveBeenCalled();
        await accept(latest());
        expect(subscriptionOf(latest())).toBeDefined();
    });

    it('should ask the server about the session from the second attempt on, without limit', async () => {
        await init();
        sessionService.ensureAccess.mockClear();

        for (let attempt = 0; attempt < 12; attempt++) {
            latest().open();
            await tick();
            // how the server refuses a connection
            latest().close(4403, 'Unauthorized');
            await tick(interval);
        }

        expect(sockets()).toHaveLength(13);
        expect(sessionService.ensureAccess).toHaveBeenCalledTimes(1);
        expect(sessionService.refresh).toHaveBeenCalledTimes(11);
    });

    it.each([
        [
            'a close the library does not retry',
            (s: FakeWebSocket) => s.close(4500, 'Internal server error'),
        ],
        [
            'a completed subscription',
            (s: FakeWebSocket) =>
                s.receive({ id: subscriptionOf(s).id, type: 'complete' }),
        ],
        [
            'a refused subscription',
            (s: FakeWebSocket) =>
                s.receive({
                    id: subscriptionOf(s).id,
                    type: 'error',
                    payload: [{ message: 'x' }],
                }),
        ],
    ])('should subscribe again after %s', async (_, end) => {
        await init();
        await accept(latest());

        end(latest());
        await tick(interval);

        expect(sockets()).toHaveLength(2);
        await accept(latest());
        push({ __typename: 'Message', id: '1' });
        expect(handlers[0]).toHaveBeenCalledTimes(1);
    });

    it.each([
        ['the handlers are removed', () => service.removeHandlers()],
        ['the session is lost', () => sessionLost.next()],
    ])('should close the connection for good when %s', async (_, stop) => {
        await init();
        await accept(latest());

        stop();
        await tick(interval * 3);

        expect(sockets()).toHaveLength(1);
        expect(latest().readyState).toBe(FakeWebSocket.CLOSED);
    });

    it('should not reconnect when stopped while waiting to retry', async () => {
        await init();
        await accept(latest());
        latest().drop();
        await tick();

        sessionLost.next();
        await tick(interval * 3);

        expect(sockets()).toHaveLength(1);
        expect(sessionService.refresh).not.toHaveBeenCalled();
    });

    const pings = (socket: FakeWebSocket) =>
        socket.sent.filter((message) => message.type === 'ping').length;

    it('should keep a connection whose pings are answered', async () => {
        await init();
        await accept(latest());

        for (let i = 1; i <= 3; i++) {
            await tick(15_000);
            expect(pings(latest())).toBe(i);
            latest().receive({ type: 'pong' });
        }
        await tick(14_999);

        expect(sockets()).toHaveLength(1);
        expect(latest().readyState).toBe(FakeWebSocket.OPEN);
    });

    it('should drop a silent connection and reconnect', async () => {
        await init();
        await accept(latest());

        await tick(15_000);
        expect(pings(latest())).toBe(1);
        await tick(15_000);
        expect(sockets()[0].readyState).toBe(FakeWebSocket.CLOSED);
        await tick(interval);

        expect(sockets()).toHaveLength(2);
    });

    it('should connect again when initialised after being stopped', async () => {
        await init();
        await accept(latest());
        service.removeHandlers();
        await tick();

        await init();
        await accept(latest());
        push({ __typename: 'Message', id: '1' });

        expect(sockets()).toHaveLength(2);
        expect(handlers[0]).toHaveBeenCalledTimes(1);
    });
});
