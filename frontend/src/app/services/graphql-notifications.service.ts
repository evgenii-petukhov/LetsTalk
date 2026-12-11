import { inject, Injectable } from '@angular/core';
import { Client, createClient } from 'graphql-ws';
import { environment } from '../../environments/environment';
import {
    ImagePreviewDto,
    LinkPreviewDto,
    MessageDto,
} from '../api-client/api-client';
import {
    NotificationsDocument,
    NotificationsSubscription,
} from '../graphql/generated/notifications';
import { nullsToUndefined } from '../helpers/nulls-to-undefined.helper';
import { NotificationsTransport } from './notifications-transport';
import { SessionService } from './session.service';

// A connection can die without being closed (a network change): ping it, and give up on it when no answer comes.
// SignalR uses the same intervals.
const PING_INTERVAL = 15_000;
const PONG_TIMEOUT = 15_000;

type Handlers = Parameters<NotificationsTransport['init']>;

// One per init: a callback that arrives after the connection was dropped finds another one, or none
interface Connection {
    readonly handlers: Handlers;
    client?: Client;
    unsubscribe?: () => void;
    reopenTimerId?: number;
    pongTimerId?: number;
}

// The notifications of GraphQL mode: one subscription over graphql-ws (spec 007, FR-004 and D13).
// It reconnects without limit, also after a refused connection, until the handlers are removed or the session ends.
@Injectable({
    providedIn: 'root',
})
export class GraphqlNotificationsService implements NotificationsTransport {
    private readonly sessionService = inject(SessionService);
    private readonly interval =
        environment.services.notifications.connectionInterval;
    private connection: Connection | null = null;

    constructor() {
        this.sessionService.sessionLost.subscribe(() => this.removeHandlers());
    }

    async init(...handlers: Handlers): Promise<void> {
        if (this.connection) {
            return;
        }

        // set before waiting, so a second call does not open a second connection
        const connection: Connection = { handlers };
        this.connection = connection;

        // The handshake carries the access cookie
        if (!(await this.sessionService.ensureAccess())) {
            this.removeHandlers();
            return;
        }

        if (this.connection === connection) {
            this.open(connection);
        }
    }

    removeHandlers(): void {
        const connection = this.connection;
        this.connection = null;

        if (connection) {
            window.clearTimeout(connection.reopenTimerId);
            this.close(connection);
        }
    }

    private open(connection: Connection): void {
        connection.client = createClient({
            // the browser sends the HttpOnly session cookie with the WebSocket handshake
            url: environment.services.notifications.url.replace(/^http/, 'ws'),
            retryAttempts: Infinity,
            // by default a connection that could not be made at all is not tried again
            shouldRetry: () => true,
            retryWait: (retries) => this.waitToRetry(connection, retries),
            keepAlive: PING_INTERVAL,
            on: {
                connected: () => console.log('Notification service: connected'),
                ping: (received) => {
                    if (!received) {
                        connection.pongTimerId = window.setTimeout(
                            () => connection.client?.terminate(),
                            PONG_TIMEOUT,
                        );
                    }
                },
                pong: () => window.clearTimeout(connection.pongTimerId),
                closed: () => window.clearTimeout(connection.pongTimerId),
            },
        });

        connection.unsubscribe =
            connection.client.subscribe<NotificationsSubscription>(
                { query: NotificationsDocument.toString() },
                {
                    next: ({ data }) => {
                        if (this.connection === connection && data) {
                            this.dispatch(connection, data.notifications);
                        }
                    },
                    // The client gives up on some close codes, and the server can end the subscription
                    error: () => this.reopenLater(connection),
                    complete: () => this.reopenLater(connection),
                },
            );
    }

    private close(connection: Connection): void {
        window.clearTimeout(connection.pongTimerId);
        // Unsubscribing first also cancels a retry that is waiting
        connection.unsubscribe?.();
        // rejects when no connection was open, which is fine here
        Promise.resolve(connection.client?.dispose()).catch(() => undefined);
    }

    // Before the first attempt renew the access token if it may have expired. A refused attempt shows that
    // the guess was wrong or that the server is down: ask the server about the session, which renews it
    // when it has expired.
    private async waitToRetry(
        connection: Connection,
        retries: number,
    ): Promise<void> {
        await new Promise((resolve) =>
            window.setTimeout(resolve, this.interval),
        );

        if (this.connection === connection) {
            await (retries === 0
                ? this.sessionService.ensureAccess()
                : this.sessionService.refresh());
        }
    }

    private reopenLater(connection: Connection): void {
        if (this.connection !== connection) {
            return;
        }

        this.close(connection);
        connection.reopenTimerId = window.setTimeout(async () => {
            await this.sessionService.refresh();
            if (this.connection === connection) {
                this.open(connection);
            }
        }, this.interval);
    }

    private dispatch(
        connection: Connection,
        notification: NotificationsSubscription['notifications'],
    ): void {
        const [
            messageHandler,
            linkPreviewHandler,
            imagePreviewHandler,
            incomingCallHandler,
            establishConnectionHandler,
        ] = connection.handlers;
        const { __typename, ...fields } = nullsToUndefined(notification);

        // graphql-ws would drop the connection if a handler threw into it
        try {
            switch (__typename) {
                case 'Message':
                    void messageHandler(MessageDto.fromJS(fields));
                    break;
                case 'LinkPreview':
                    linkPreviewHandler(LinkPreviewDto.fromJS(fields));
                    break;
                case 'ImagePreview':
                    imagePreviewHandler(ImagePreviewDto.fromJS(fields));
                    break;
                case 'IncomingCall':
                    incomingCallHandler(fields);
                    break;
                case 'EstablishConnection':
                    establishConnectionHandler(fields);
                    break;
            }
        } catch (error) {
            console.error('Notification service: a handler failed', error);
        }
    }
}
