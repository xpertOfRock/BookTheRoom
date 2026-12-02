import { useEffect, useState } from "react";
import {
  Alert,
  AlertIcon,
  Button,
  FormControl,
  FormErrorMessage,
  FormHelperText,
  FormLabel,
  Input,
  InputGroup,
  InputLeftAddon,
  Modal,
  ModalBody,
  ModalCloseButton,
  ModalContent,
  ModalFooter,
  ModalHeader,
  ModalOverlay,
  Select,
  SimpleGrid,
  Stack,
  Textarea,
} from "@chakra-ui/react";
import ImagePicker from "./ImagePicker";
import { ROOM_CATEGORIES } from "../rooms/subcomponents/Rooms/Room";
import { adminCreateRoom, adminUpdateRoom } from "../../services/admin";

const EMPTY = { name: "", description: "", number: "", price: "", category: "1" };

// Same limits as Create/UpdateRoomCommandValidator on the backend.
const validate = (v, isEdit, fileCount, takenNumbers) => ({
  name:
    (!v.name.trim() && "Enter the room name") ||
    (v.name.trim().length < 3 && "At least 3 characters") ||
    (v.name.length > 100 && "Max 100 characters"),
  description: (!v.description.trim() && "Describe the room") || (v.description.length > 3000 && "Max 3000 characters"),
  number:
    !isEdit &&
    ((!(Number(v.number) > 0) && "Enter a room number greater than 0") ||
      (!Number.isInteger(Number(v.number)) && "Whole numbers only") ||
      (takenNumbers.includes(Number(v.number)) && `Room №${v.number} already exists in this hotel`)),
  price: !(Number(v.price) > 0) && "Enter a price greater than 0",
  images: !isEdit && fileCount === 0 && "Add at least one photo",
});

/** Create a room (room = null) or edit one (room = API room details). */
function RoomFormModal({ isOpen, onClose, hotelId, room, takenNumbers = [], onSaved }) {
  const isEdit = Boolean(room);
  const [values, setValues] = useState(EMPTY);
  const [files, setFiles] = useState([]);
  const [touched, setTouched] = useState({});
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!isOpen) return;
    setValues(
      room
        ? {
            name: room.name ?? "",
            description: room.description ?? "",
            number: String(room.number),
            price: String(room.price),
            // Category 0 exists in old data but isn't a valid enum value: default to "One bed".
            category: String(ROOM_CATEGORIES.has(room.category) ? room.category : 1),
          }
        : EMPTY
    );
    setFiles([]);
    setTouched({});
    setError("");
  }, [isOpen, room]);

  const errors = validate(values, isEdit, files.length, takenNumbers);
  const hasErrors = Object.values(errors).some(Boolean);
  const invalid = (name) => Boolean(touched[name] && errors[name]);

  const field = (name) => ({
    value: values[name],
    onChange: (e) => setValues((v) => ({ ...v, [name]: e.target.value })),
    onBlur: () => setTouched((t) => ({ ...t, [name]: true })),
  });

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (hasErrors) {
      setTouched(Object.fromEntries(Object.keys(errors).map((k) => [k, true])));
      return;
    }

    // CreateRoomForm uses Title / PricePerNight, UpdateRoomForm uses Name / Price.
    const data = new FormData();
    data.append(isEdit ? "Name" : "Title", values.name.trim());
    data.append("Description", values.description.trim());
    data.append(isEdit ? "Price" : "PricePerNight", values.price);
    data.append("Category", values.category);
    if (!isEdit) data.append("Number", values.number);
    files.forEach((f) => data.append("Images", f));

    setSaving(true);
    setError("");
    const result = isEdit
      ? await adminUpdateRoom(hotelId, room.number, data)
      : await adminCreateRoom(hotelId, data);
    setSaving(false);

    if (!result.ok) {
      setError(result.message);
      return;
    }
    onSaved(isEdit ? `Room №${room.number} updated` : `Room №${values.number} created`);
    onClose();
  };

  return (
    <Modal isOpen={isOpen} onClose={saving ? () => {} : onClose} size="2xl" scrollBehavior="inside">
      <ModalOverlay backdropFilter="blur(2px)" />
      <ModalContent as="form" onSubmit={handleSubmit} borderRadius="2xl" noValidate>
        <ModalHeader>{isEdit ? `Edit room №${room.number}` : "New room"}</ModalHeader>
        <ModalCloseButton isDisabled={saving} />
        <ModalBody>
          <Stack spacing={5}>
            <SimpleGrid columns={{ base: 1, sm: 3 }} spacing={4}>
              <FormControl isRequired={!isEdit} isInvalid={invalid("number")}>
                <FormLabel fontSize="sm">Room number</FormLabel>
                <InputGroup>
                  <InputLeftAddon>№</InputLeftAddon>
                  <Input {...field("number")} type="number" min={1} isDisabled={isEdit} autoFocus={!isEdit} />
                </InputGroup>
                {isEdit && <FormHelperText>The number can’t be changed.</FormHelperText>}
                <FormErrorMessage>{errors.number}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("price")}>
                <FormLabel fontSize="sm">Price per night</FormLabel>
                <InputGroup>
                  <InputLeftAddon>$</InputLeftAddon>
                  <Input {...field("price")} type="number" min={1} step="0.01" />
                </InputGroup>
                <FormErrorMessage>{errors.price}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired>
                <FormLabel fontSize="sm">Category</FormLabel>
                <Select {...field("category")}>
                  {[...ROOM_CATEGORIES].map(([value, label]) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </Select>
              </FormControl>
            </SimpleGrid>

            <FormControl isRequired isInvalid={invalid("name")}>
              <FormLabel fontSize="sm">Name</FormLabel>
              <Input {...field("name")} maxLength={100} placeholder="e.g. Deluxe Double Room — City View" autoFocus={isEdit} />
              <FormErrorMessage>{errors.name}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired isInvalid={invalid("description")}>
              <FormLabel fontSize="sm">Description</FormLabel>
              <Textarea {...field("description")} rows={4} maxLength={3000} />
              <FormHelperText textAlign="right">{values.description.length} / 3000</FormHelperText>
              <FormErrorMessage>{errors.description}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired={!isEdit} isInvalid={invalid("images")}>
              <FormLabel fontSize="sm">Photos</FormLabel>
              <ImagePicker files={files} onChange={setFiles} existing={room?.images?.filter(Boolean) ?? []} isInvalid={invalid("images")} />
              <FormErrorMessage>{errors.images}</FormErrorMessage>
            </FormControl>

            {error && (
              <Alert status="error" borderRadius="md">
                <AlertIcon />
                {error}
              </Alert>
            )}
          </Stack>
        </ModalBody>
        <ModalFooter gap={3}>
          <Button variant="ghost" onClick={onClose} isDisabled={saving}>
            Cancel
          </Button>
          <Button type="submit" isLoading={saving} loadingText={files.length ? "Uploading photos…" : "Saving…"}>
            {isEdit ? "Save changes" : "Create room"}
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default RoomFormModal;
