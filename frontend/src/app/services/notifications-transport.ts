import {
    IImagePreviewDto,
    ILinkPreviewDto,
    IMessageDto,
} from '../api-client/api-client';
import { EstablishConnection } from '../models/establish-connection';
import { IncomingCall } from '../models/incoming-call';

// The live connection of the app: SignalR in REST mode, a GraphQL subscription in GraphQL mode (spec 007, D11)
export abstract class NotificationsTransport {
    // Connects and keeps the connection up until removeHandlers or the end of the session
    abstract init(
        messageHandler: (messageDto: IMessageDto) => Promise<void>,
        linkPreviewHandler: (response: ILinkPreviewDto) => void,
        imagePreviewHandler: (response: IImagePreviewDto) => void,
        incomingCallHandler: (response: IncomingCall) => void,
        establishConnectionHandler: (response: EstablishConnection) => void,
    ): Promise<void>;

    abstract removeHandlers(): void;
}
